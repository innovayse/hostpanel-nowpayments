using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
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
    /// the limit (see <see cref="PluginHttp.ReadBoundedAsync"/>).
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
    /// Sends the calls and reads the answers with a deadline and a size limit, on a clock a test can drive.
    /// </summary>
    private readonly PluginHttp _pluginHttp;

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
        _pluginHttp = new PluginHttp(time);
    }

    /// <inheritdoc/>
    /// <exception cref="NowPaymentsApiException">NOWPayments refused the call or could not be reached.</exception>
    public async Task<NowPaymentsInvoice> CreateInvoiceAsync(
        PaymentInstruction instruction,
        NowPaymentsCurrency currency,
        string callbackUrl,
        NowPaymentsInvoiceOptions options,
        CancellationToken ct)
    {
        var body = NowPaymentsRequests.CreateInvoice(instruction, currency, callbackUrl, options);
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
    /// <exception cref="NowPaymentsApiException">NOWPayments refused the call or could not be reached.</exception>
    public async Task<decimal?> GetMinimumAmountAsync(string coin, NowPaymentsCurrency currency, CancellationToken ct)
    {
        var text = await SendAsync(
            HttpMethod.Get,
            NowPaymentsEndpoints.MinimumAmount(coin, currency.Alpha),
            NowPaymentsOperation.GetMinimumAmount,
            null,
            ct);
        return Read<NowPaymentsMinAmountWire>(text, NowPaymentsOperation.GetMinimumAmount).FiatEquivalent;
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
    /// Sorts a fault of the HTTP exchange into the kind a caller can act on: an answer from another address, an answer
    /// over the size limit, or no usable answer at all (a refused or dropped connection, or a deadline).
    /// </summary>
    /// <param name="fault">What went wrong.</param>
    /// <returns>The failure kind.</returns>
    private static NowPaymentsFailureKind KindOf(PluginHttpFault fault)
    {
        return fault switch
        {
            PluginHttpFault.UnexpectedHost => NowPaymentsFailureKind.Redirected,
            PluginHttpFault.TooLarge => NowPaymentsFailureKind.UnreadableAnswer,
            _ => NowPaymentsFailureKind.Transport,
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
    /// reached in time. A cancellation the caller asked for stays an <see cref="OperationCanceledException"/>.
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

        HttpStatusCode status = default;
        try
        {
            using var response = await _pluginHttp.SendAsync(_http, request, RequestTimeout, ct);
            status = response.StatusCode;
            PluginHttp.EnsureFinalHost(response, address);
            var bytes = await _pluginHttp.ReadBoundedAsync(response, MaxResponseBytes, RequestTimeout, ct);
            var text = Encoding.UTF8.GetString(bytes);
            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, status, text);
        }
        catch (PluginHttpException ex)
        {
            // Only the fault is logged and nothing is chained: the text of a fault can quote the address.
            _logger.LogWarning("NOWPayments {Operation} did not complete: {Fault}", operation, ex.Fault);
            var kind = KindOf(ex.Fault);
            var reported = kind == NowPaymentsFailureKind.UnreadableAnswer ? (int)status : 0;
            throw new NowPaymentsApiException(operation, kind, reported);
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
