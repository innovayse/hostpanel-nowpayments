using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Exceptions;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure;

/// <summary>
/// Low-level HTTP client for the NOWPayments REST API calls this plugin makes: create an invoice and read a payment. It
/// turns every failure into a <see cref="NowPaymentsApiException"/> and never logs or reports the API key or a response body.
/// </summary>
internal sealed class NowPaymentsApiClient : INowPaymentsApi
{
    /// <summary>The header that carries the API key.</summary>
    private const string ApiKeyHeader = "x-api-key";

    /// <summary>The media type of every request body and of the answers asked for.</summary>
    private const string JsonMediaType = "application/json";

    /// <summary>The longest one call to NOWPayments may take before it counts as a transport failure.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>HTTP client used for every call to NOWPayments.</summary>
    private readonly HttpClient _http;

    /// <summary>The environment and the API key.</summary>
    private readonly NowPaymentsClientOptions _options;

    /// <summary>Structured logger; the key and bodies are never logged.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the client.</summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="options">The environment and API key.</param>
    /// <param name="logger">Structured logger.</param>
    public NowPaymentsApiClient(HttpClient http, NowPaymentsClientOptions options, ILogger logger)
    {
        _http = http;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <exception cref="NowPaymentsApiException">NOWPayments refused the call or could not be reached.</exception>
    public async Task<NowPaymentsInvoice> CreateInvoiceAsync(
        PaymentInstruction instruction, NowPaymentsCurrency currency, string callbackUrl, CancellationToken ct)
    {
        var body = NowPaymentsRequests.CreateInvoice(instruction, currency, callbackUrl);
        var text = await SendAsync(HttpMethod.Post, NowPaymentsEndpoints.Invoice, NowPaymentsOperations.CreateInvoice, body, ct);
        return Read<NowPaymentsInvoiceWire>(text, NowPaymentsOperations.CreateInvoice).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="NowPaymentsApiException">NOWPayments refused the key or could not be reached.</exception>
    public async Task CheckApiKeyAsync(CancellationToken ct)
    {
        await SendAsync(HttpMethod.Get, NowPaymentsEndpoints.AuthenticatedProbe, NowPaymentsOperations.CheckApiKey, null, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="NowPaymentsApiException">NOWPayments refused the call, could not be reached, or answered with a payment the plugin cannot read.</exception>
    public async Task<NowPaymentsPayment> GetPaymentAsync(string paymentId, CancellationToken ct)
    {
        var text = await SendAsync(HttpMethod.Get, NowPaymentsEndpoints.Payment(paymentId), NowPaymentsOperations.GetPayment, null, ct);
        return Read<NowPaymentsPaymentWire>(text, NowPaymentsOperations.GetPayment).ToDomain()
            ?? throw new NowPaymentsApiException(NowPaymentsOperations.GetPayment, NowPaymentsApiException.UnusableResponse, null);
    }

    /// <summary>Sends a call with the API key and returns the body of a success answer.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path below the environment's host.</param>
    /// <param name="operation">What is being done, for the error message.</param>
    /// <param name="jsonBody">The JSON body, or <see langword="null"/> for none.</param>
    /// <param name="ct">Cancellation token of the caller; a cancellation the caller asked for stays a cancellation.</param>
    /// <returns>The response body text.</returns>
    /// <exception cref="NowPaymentsApiException">NOWPayments answered with a failure status, or could not be reached in time.</exception>
    private async Task<string> SendAsync(HttpMethod method, string path, string operation, string? jsonBody, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, new Uri(NowPaymentsEndpoints.BaseAddress(_options.Mode) + path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        request.Headers.TryAddWithoutValidation(ApiKeyHeader, _options.ApiKey);
        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, JsonMediaType);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(RequestTimeout);
        try
        {
            using var response = await _http.SendAsync(request, timeout.Token);
            var text = await response.Content.ReadAsStringAsync(timeout.Token);
            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, (int)response.StatusCode, text);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            // Only the timeout fired: the caller did not cancel.
            _logger.LogWarning("NOWPayments {Operation} timed out", operation);
            throw new NowPaymentsApiException(operation, NowPaymentsApiException.TransportFailure, null, ex);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning("NOWPayments {Operation} could not reach NOWPayments: {Reason}", operation, ex.GetType().Name);
            throw new NowPaymentsApiException(operation, NowPaymentsApiException.TransportFailure, null, ex);
        }
    }

    /// <summary>Builds the exception for a failure answer, taking only the error code from the body.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="httpStatus">The HTTP status.</param>
    /// <param name="text">The response body text; read for the code and discarded.</param>
    /// <returns>The exception.</returns>
    private NowPaymentsApiException Failure(string operation, int httpStatus, string text)
    {
        string? code = null;
        try
        {
            code = JsonSerializer.Deserialize<NowPaymentsErrorWire>(text, NowPaymentsJson.Options)?.Code;
        }
        catch (JsonException)
        {
            // An HTML or empty error page: the status alone is reported.
        }

        _logger.LogWarning("NOWPayments {Operation} answered HTTP {Status} {ErrorCode}", operation, httpStatus, code);
        return new NowPaymentsApiException(operation, httpStatus, code);
    }

    /// <summary>Reads a success body into a wire record.</summary>
    /// <typeparam name="T">The wire record.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The record.</returns>
    /// <exception cref="NowPaymentsApiException">The body is not the JSON the call promises.</exception>
    private static T Read<T>(string text, string operation)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(text, NowPaymentsJson.Options)
                ?? throw new NowPaymentsApiException(operation, NowPaymentsApiException.UnusableResponse, null);
        }
        catch (JsonException ex)
        {
            throw new NowPaymentsApiException(operation, NowPaymentsApiException.UnusableResponse, null, ex);
        }
    }
}
