using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Exceptions;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure;

/// <summary>
/// Low-level HTTP client for the NOWPayments REST API calls this plugin makes: create an invoice and read a payment. It
/// turns every failure into a <see cref="NowPaymentsApiException"/> and never logs or reports the API key or a response
/// body.
/// </summary>
internal sealed class NowPaymentsApiClient : INowPaymentsApi
{
    /// <summary>
    /// The most bytes of one answer the client reads, 256 KiB. An invoice or a payment is a few kilobytes, so a longer
    /// answer is not the one the call promises, for a success and a failure alike. An answer that announces more is
    /// refused without a byte of it being read; one that does not announce its length is dropped as soon as it passes
    /// the limit.
    /// </summary>
    public const int MaxResponseBytes = 262_144;

    /// <summary>
    /// The header that carries the API key.
    /// </summary>
    private const string ApiKeyHeader = "x-api-key";

    /// <summary>
    /// The media type of every request body and of the answers asked for.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The size of one read from the answer stream, in bytes.
    /// </summary>
    private const int ReadChunkBytes = 8_192;

    /// <summary>
    /// The longest one call to NOWPayments may take before it counts as a transport failure.
    /// </summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// HTTP client used for every call to NOWPayments.
    /// </summary>
    private readonly HttpClient _http;

    /// <summary>
    /// The environment and the API key.
    /// </summary>
    private readonly NowPaymentsClientOptions _options;

    /// <summary>
    /// Structured logger; the key and bodies are never logged.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The clock the request timeout runs on, so a test can drive it.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="options">The environment and API key.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="time">The clock the request timeout runs on.</param>
    public NowPaymentsApiClient(
        HttpClient http, NowPaymentsClientOptions options, ILogger logger, TimeProvider time)
    {
        _http = http;
        _options = options;
        _logger = logger;
        _time = time;
    }

    /// <inheritdoc/>
    /// <exception cref="NowPaymentsApiException">NOWPayments refused the call or could not be reached.</exception>
    public async Task<NowPaymentsInvoice> CreateInvoiceAsync(
        PaymentInstruction instruction, NowPaymentsCurrency currency, string callbackUrl, CancellationToken ct)
    {
        var body = NowPaymentsRequests.CreateInvoice(instruction, currency, callbackUrl);
        var text = await SendAsync(
            HttpMethod.Post, NowPaymentsEndpoints.Invoice, NowPaymentsOperation.CreateInvoice, body, ct);
        return Read<NowPaymentsInvoiceWire>(text, NowPaymentsOperation.CreateInvoice).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="NowPaymentsApiException">NOWPayments refused the key or could not be reached.</exception>
    public async Task CheckApiKeyAsync(CancellationToken ct)
    {
        await SendAsync(
            HttpMethod.Get, NowPaymentsEndpoints.AuthenticatedProbe, NowPaymentsOperation.CheckApiKey, null, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="NowPaymentsApiException">
    /// NOWPayments refused the call, did not know the payment, could not be reached, or answered with a payment the
    /// plugin cannot read.
    /// </exception>
    public async Task<NowPaymentsPayment> GetPaymentAsync(string paymentId, CancellationToken ct)
    {
        var text = await SendAsync(
            HttpMethod.Get, NowPaymentsEndpoints.Payment(paymentId), NowPaymentsOperation.GetPayment, null, ct);
        return Read<NowPaymentsPaymentWire>(text, NowPaymentsOperation.GetPayment).ToDomain()
            ?? throw new NowPaymentsApiException(
                NowPaymentsOperation.GetPayment, NowPaymentsFailureKind.UnreadableAnswer);
    }

    /// <summary>
    /// Tells whether an answer came from the address the request was sent to. The shared HTTP client follows redirects,
    /// and it would send the API key header on to wherever a redirect points; the final scheme, host and port must
    /// still be the ones called before a byte of the answer is read.
    /// </summary>
    /// <param name="response">The answer.</param>
    /// <param name="address">The address the request was sent to.</param>
    /// <returns><see langword="true"/> when the answer was produced by the same scheme, host and port.</returns>
    private static bool StaysOnHost(HttpResponseMessage response, Uri address)
    {
        return response.RequestMessage?.RequestUri is { IsAbsoluteUri: true } final
            && final.Scheme == address.Scheme
            && string.Equals(final.Host, address.Host, StringComparison.OrdinalIgnoreCase)
            && final.Port == address.Port;
    }

    /// <summary>
    /// Reads the body of an answer as UTF-8 text, but never more than <see cref="MaxResponseBytes"/> bytes. The answer
    /// arrives with its headers read only (see <see cref="SendAsync"/>), so the body is still on the wire when this
    /// starts: a body that announces more than the limit is refused with none of it read.
    /// </summary>
    /// <param name="content">The body of the answer.</param>
    /// <param name="ct">Cancellation token, including the timeout of the call.</param>
    /// <returns>The text, or <see langword="null"/> when the body is longer than the limit.</returns>
    private static async Task<string?> ReadCappedAsync(HttpContent content, CancellationToken ct)
    {
        if (content.Headers.ContentLength > MaxResponseBytes)
        {
            return null;
        }

        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[ReadChunkBytes];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > MaxResponseBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    /// <summary>
    /// Reads the error code of a failure body.
    /// </summary>
    /// <param name="text">The response body text.</param>
    /// <returns>
    /// The code when the body is an object holding one of the right shape, otherwise <see langword="null"/>.
    /// </returns>
    private static string? ReadErrorCode(string text)
    {
        try
        {
            return NowPaymentsErrorCodes.Normalize(JsonSerializer.Deserialize<NowPaymentsErrorWire>(text)?.Code);
        }
        catch (JsonException)
        {
            // An HTML page, a list or an empty body: the status alone is reported.
            return null;
        }
    }

    /// <summary>
    /// Reads a success body into a wire record.
    /// </summary>
    /// <typeparam name="T">The wire record.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The record.</returns>
    /// <exception cref="NowPaymentsApiException">The body is not the JSON the call promises.</exception>
    private static T Read<T>(string text, NowPaymentsOperation operation)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(text)
                ?? throw new NowPaymentsApiException(operation, NowPaymentsFailureKind.UnreadableAnswer);
        }
        catch (JsonException)
        {
            // The fault is dropped, not chained: its text can quote the body.
            throw new NowPaymentsApiException(operation, NowPaymentsFailureKind.UnreadableAnswer);
        }
    }

    /// <summary>
    /// Sorts a failure status into the kind a caller can act on: a limit and a fault of the server can pass, any other
    /// status is a refusal.
    /// </summary>
    /// <param name="status">The HTTP status of the failure answer.</param>
    /// <returns>The failure kind.</returns>
    private static NowPaymentsFailureKind KindOf(HttpStatusCode status)
    {
        return status switch
        {
            HttpStatusCode.TooManyRequests => NowPaymentsFailureKind.RateLimited,
            >= HttpStatusCode.InternalServerError => NowPaymentsFailureKind.ServerError,
            _ => NowPaymentsFailureKind.Refused,
        };
    }

    /// <summary>
    /// Sends a call with the API key and returns the body of a success answer.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path below the environment's host.</param>
    /// <param name="operation">What is being done, for the error message.</param>
    /// <param name="jsonBody">The JSON body, or <see langword="null"/> for none.</param>
    /// <param name="ct">
    /// Cancellation token of the caller; a cancellation the caller asked for stays a cancellation.
    /// </param>
    /// <returns>The response body text.</returns>
    /// <exception cref="NowPaymentsApiException">
    /// NOWPayments answered with a failure status, from another address or with too long a body, or could not be
    /// reached in time.
    /// </exception>
    private async Task<string> SendAsync(
        HttpMethod method, string path, NowPaymentsOperation operation, string? jsonBody, CancellationToken ct)
    {
        var address = new Uri(NowPaymentsEndpoints.BaseAddress(_options.Mode) + path);
        using var request = new HttpRequestMessage(method, address);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        request.Headers.TryAddWithoutValidation(ApiKeyHeader, _options.ApiKey);
        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, JsonMediaType);
        }

        using var timer = new CancellationTokenSource(RequestTimeout, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timer.Token);
        try
        {
            // The headers only: with the default the client reads the whole body into memory before it returns, which
            // would make the limit on the body below no limit at all.
            using var response = await _http.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            if (!StaysOnHost(response, address))
            {
                _logger.LogWarning(
                    "NOWPayments {Operation} was answered from another address, so the answer was dropped",
                    operation);
                throw new NowPaymentsApiException(operation, NowPaymentsFailureKind.Redirected);
            }

            var text = await ReadCappedAsync(response.Content, linked.Token);
            if (text is null)
            {
                _logger.LogWarning(
                    "NOWPayments {Operation} answered with more than {MaxBytes} bytes", operation, MaxResponseBytes);
                throw new NowPaymentsApiException(
                    operation, NowPaymentsFailureKind.UnreadableAnswer, (int)response.StatusCode);
            }

            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, response.StatusCode, text);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Only the timeout fired: the caller did not cancel.
            _logger.LogWarning("NOWPayments {Operation} timed out", operation);
            throw new NowPaymentsApiException(operation, NowPaymentsFailureKind.Transport);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            // Only the type is logged and nothing is chained: the text of the fault can quote the address. An
            // IOException is the body breaking off after the headers were read.
            _logger.LogWarning(
                "NOWPayments {Operation} could not reach NOWPayments: {Reason}", operation, ex.GetType().Name);
            throw new NowPaymentsApiException(operation, NowPaymentsFailureKind.Transport);
        }
    }

    /// <summary>
    /// Builds the exception for a failure answer, taking only the error code from the body. Only a read of a payment
    /// that NOWPayments answers with 404 and the not-found code is an unknown payment; any other 404 stays a refusal so
    /// a wrong path or setting is never read as a declined payment.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">The response body text; read for the one safe field and discarded.</param>
    /// <returns>The exception.</returns>
    private NowPaymentsApiException Failure(NowPaymentsOperation operation, HttpStatusCode status, string text)
    {
        var code = ReadErrorCode(text);
        _logger.LogWarning(
            "NOWPayments {Operation} answered HTTP {Status} {ErrorCode}", operation, (int)status, code);

        var unknownPayment = status == HttpStatusCode.NotFound
            && operation == NowPaymentsOperation.GetPayment
            && code == NowPaymentsErrorCodes.PaymentNotFound;
        if (unknownPayment)
        {
            return new NowPaymentsApiException(operation, NowPaymentsFailureKind.PaymentNotFound, (int)status, code);
        }

        return new NowPaymentsApiException(operation, KindOf(status), (int)status, code);
    }
}
