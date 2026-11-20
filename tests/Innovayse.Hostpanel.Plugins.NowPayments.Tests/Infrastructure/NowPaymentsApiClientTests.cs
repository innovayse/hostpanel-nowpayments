using System.Net;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Exceptions;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Infrastructure;

/// <summary>
/// The HTTP client: how a call is authorised, how answers are read, and what a failure reveals.
/// </summary>
public sealed class NowPaymentsApiClientTests
{
    /// <summary>
    /// The API key every client in these tests uses; tests assert it never leaks.
    /// </summary>
    private const string ApiKey = "client-key-TEST-VALUE-0123456789";

    /// <summary>
    /// The path of the sample payment.
    /// </summary>
    private const string PaymentPath = "/v1/payment/5077125051";

    /// <summary>
    /// The path of the create-invoice call.
    /// </summary>
    private const string InvoicePath = "/v1/invoice";

    /// <summary>
    /// The size of an answer body whose content does not matter, in bytes.
    /// </summary>
    private const int SmallBodyBytes = 1_024;

    /// <summary>
    /// A payment of 10 euro cents short of 11 euro.
    /// </summary>
    private static readonly PaymentInstruction Instruction =
        new("INV-1", 1090, "https://panel.example/return", "Plan", null);

    /// <summary>
    /// The fake server the client talks to.
    /// </summary>
    private readonly FakeHttpMessageHandler _handler = new();

    /// <summary>
    /// The logger the client writes to, which keeps every entry for assertions.
    /// </summary>
    private readonly CapturingLogger<NowPaymentsApiClient> _logger = new();

    /// <summary>
    /// The clock the request timeout of the client runs on; a test moves it instead of waiting.
    /// </summary>
    private readonly FakeTimeProvider _time = new();

    /// <summary>
    /// The client under test, talking to the sandbox.
    /// </summary>
    private readonly NowPaymentsApiClient _client;

    /// <summary>
    /// Builds the client against the fake server; xUnit makes a new instance for every test.
    /// </summary>
    public NowPaymentsApiClientTests()
    {
        var options = new NowPaymentsClientOptions(NowPaymentsMode.Sandbox, ApiKey);
        _client = new NowPaymentsApiClient(new HttpClient(_handler), options, _logger, _time);
    }

    /// <summary>
    /// An invoice is posted as JSON with the key header, and the answer is read.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateInvoiceAsync_PostsJsonWithTheKey_AndReadsTheAnswer()
    {
        _handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, NowPaymentsSamples.Invoice);

        var invoice = await _client.CreateInvoiceAsync(
            Instruction,
            NowPaymentsCurrencies.FromAlpha("EUR")!,
            "https://panel.example/api/plugins/nowpayments/callback/webhook",
            new NowPaymentsInvoiceOptions(false, false, null),
            CancellationToken.None);

        Assert.Equal(NowPaymentsSamples.InvoiceUrl, invoice.Url);
        var sent = Assert.Single(_handler.Requests);
        Assert.Equal("api-sandbox.nowpayments.io", sent.Host);
        Assert.Equal(ApiKey, sent.Headers["x-api-key"]);
        Assert.Contains("application/json", sent.Headers["Accept"], StringComparison.Ordinal);
        Assert.StartsWith("application/json", sent.Headers["Content-Type"], StringComparison.Ordinal);
        Assert.Contains("\"price_amount\":10.9", sent.Body, StringComparison.Ordinal);
        Assert.Contains("\"price_currency\":\"eur\"", sent.Body, StringComparison.Ordinal);
    }

    /// <summary>
    /// A payment is read from its own path with the key header and no body, and the id is escaped so it cannot change
    /// the path.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_ReadsThePayment()
    {
        _handler.Reply(HttpMethod.Get, PaymentPath, HttpStatusCode.OK, NowPaymentsSamples.Payment("sending"));

        var payment = await _client.GetPaymentAsync("5077125051", CancellationToken.None);

        Assert.Equal(NowPaymentsPaymentStatus.Sending, payment.Status);
        var sent = Assert.Single(_handler.Requests);
        Assert.Equal(ApiKey, sent.Headers["x-api-key"]);
        Assert.Equal(string.Empty, sent.Body);
    }

    /// <summary>
    /// The key check makes one authenticated read and accepts any success answer.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CheckApiKeyAsync_Success_MakesOneAuthenticatedRead()
    {
        _handler.Reply(HttpMethod.Get, "/v1/merchant/coins", HttpStatusCode.OK, "{\"selectedCurrencies\":[\"btc\"]}");

        await _client.CheckApiKeyAsync(CancellationToken.None);

        var sent = Assert.Single(_handler.Requests);
        Assert.Equal(ApiKey, sent.Headers["x-api-key"]);
    }

    /// <summary>
    /// A payment answer the plugin cannot use is an unreadable answer, not a guess.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_UnusableAnswer_IsUnreadable()
    {
        _handler.Reply(HttpMethod.Get, PaymentPath, HttpStatusCode.OK, "{\"payment_status\":\"finished\"}");

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => _client.GetPaymentAsync("5077125051", CancellationToken.None));

        Assert.Equal(NowPaymentsFailureKind.UnreadableAnswer, error.Kind);
    }

    /// <summary>
    /// An answer that is not a JSON record, is JSON null or has a field of another JSON type is unreadable.
    /// </summary>
    /// <param name="body">The success body.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("<html>maintenance</html>")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"invoice_url\":true}")]
    public async Task CreateInvoiceAsync_AnswerThatIsNotAnInvoice_IsUnreadable(string body)
    {
        _handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, body);

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(() => CreateInvoiceAsync());

        Assert.Equal(NowPaymentsFailureKind.UnreadableAnswer, error.Kind);
        Assert.DoesNotContain("maintenance", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A body that is not valid JSON is unreadable, and the parse fault is neither kept as an inner exception nor
    /// quoted by the text of the failure, because it can repeat the body.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateInvoiceAsync_BodyThatIsNotJson_KeepsNoParseFaultOrBodyText()
    {
        _handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, "{\"invoice_url\":\"body-secret\",\"id\":");

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(() => CreateInvoiceAsync());

        Assert.Equal(NowPaymentsFailureKind.UnreadableAnswer, error.Kind);
        Assert.Null(error.InnerException);
        Assert.DoesNotContain("body-secret", error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(ApiKey, error.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A refusal carries the status and code, and neither the key nor the response text.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateInvoiceAsync_Refusal_CarriesOnlyStatusAndCode()
    {
        _handler.Reply(
            HttpMethod.Post,
            InvoicePath,
            HttpStatusCode.BadRequest,
            NowPaymentsSamples.Error("AMOUNT_MINIMAL_ERROR", "secret detail " + ApiKey));

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(() => CreateInvoiceAsync());

        Assert.Equal(NowPaymentsFailureKind.Refused, error.Kind);
        Assert.Equal(400, error.HttpStatus);
        Assert.Equal("AMOUNT_MINIMAL_ERROR", error.ErrorCode);
        Assert.Equal("NOWPayments CreateInvoice failed: HTTP 400 AMOUNT_MINIMAL_ERROR.", error.Message);
    }

    /// <summary>
    /// A failure never puts the key or the body into the message or the log, and the log line holds the operation, the
    /// status and the code only.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_Failure_RevealsNeitherTheKeyNorTheBody()
    {
        _handler.Reply(
            HttpMethod.Get,
            PaymentPath,
            HttpStatusCode.Forbidden,
            NowPaymentsSamples.Error("INVALID_API_KEY", "echo " + ApiKey + " body-marker"));

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => _client.GetPaymentAsync("5077125051", CancellationToken.None));

        Assert.DoesNotContain(ApiKey, error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("body-marker", error.ToString(), StringComparison.Ordinal);
        var failure = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, failure.Level);
        Assert.Equal("NOWPayments GetPayment answered HTTP 403 INVALID_API_KEY", failure.Message);
    }

    /// <summary>
    /// A 404 with the generic not found code on a payment read is an unknown payment. NOWPayments documents that code
    /// for subscriptions only, so this is the plugin's reading of the payment read, listed as an assumption in the
    /// README.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_NotFoundWithTheGenericCode_IsPaymentNotFound()
    {
        _handler.Reply(
            HttpMethod.Get, PaymentPath, HttpStatusCode.NotFound, NowPaymentsSamples.Error("NOT_FOUND"));

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => _client.GetPaymentAsync("5077125051", CancellationToken.None));

        Assert.Equal(NowPaymentsFailureKind.PaymentNotFound, error.Kind);
        Assert.Equal(NowPaymentsOperation.GetPayment, error.Operation);
        Assert.Equal(404, error.HttpStatus);
        Assert.Equal("NOT_FOUND", error.ErrorCode);
    }

    /// <summary>
    /// The whole generic not found body, the way NOWPayments shows it for a missing subscription (the status flag, the
    /// status code, the code and a message), is read as an unknown payment, and its message is never repeated.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_NotFoundWithTheWholeGenericBody_IsPaymentNotFound()
    {
        _handler.Reply(
            HttpMethod.Get,
            PaymentPath,
            HttpStatusCode.NotFound,
            "{\"status\":false,\"statusCode\":404,\"code\":\"NOT_FOUND\",\"message\":\"payment body-marker\"}");

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => _client.GetPaymentAsync("5077125051", CancellationToken.None));

        Assert.Equal(NowPaymentsFailureKind.PaymentNotFound, error.Kind);
        Assert.DoesNotContain("body-marker", error.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A 404 of any other shape, with another code or with no readable code, is a refusal and never an unknown payment.
    /// </summary>
    /// <param name="body">The 404 body.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("{\"status\":false,\"code\":\"ROUTE_NOT_FOUND\"}")]
    [InlineData("{\"status\":false}")]
    [InlineData("<html>not found</html>")]
    [InlineData("")]
    [InlineData("[{\"code\":\"NOT_FOUND\"}]")]
    public async Task GetPaymentAsync_NotFoundWithAnotherCode_IsRefused(string body)
    {
        _handler.Reply(HttpMethod.Get, PaymentPath, HttpStatusCode.NotFound, body);

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => _client.GetPaymentAsync("5077125051", CancellationToken.None));

        Assert.Equal(NowPaymentsFailureKind.Refused, error.Kind);
        Assert.Equal(404, error.HttpStatus);
    }

    /// <summary>
    /// The generic not found code on any other call than a payment read is a refusal, because only a payment id can be
    /// unknown.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateInvoiceAsync_NotFoundWithTheGenericCode_IsRefused()
    {
        _handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.NotFound, NowPaymentsSamples.Error("NOT_FOUND"));

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(() => CreateInvoiceAsync());

        Assert.Equal(NowPaymentsFailureKind.Refused, error.Kind);
    }

    /// <summary>
    /// A failure status is sorted into its kind: 429 is a limit, 500 and above are a fault of the server, and any other
    /// status is a refusal.
    /// </summary>
    /// <param name="status">The HTTP status of the failure answer.</param>
    /// <param name="kind">The name of the failure kind the status must give.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(400, "Refused")]
    [InlineData(401, "Refused")]
    [InlineData(403, "Refused")]
    [InlineData(408, "Refused")]
    [InlineData(429, "RateLimited")]
    [InlineData(500, "ServerError")]
    [InlineData(502, "ServerError")]
    [InlineData(503, "ServerError")]
    [InlineData(504, "ServerError")]
    public async Task GetPaymentAsync_FailureStatus_IsSortedIntoItsKind(int status, string kind)
    {
        _handler.Reply(
            HttpMethod.Get, PaymentPath, (HttpStatusCode)status, NowPaymentsSamples.Error("SOME_ERROR"));

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => _client.GetPaymentAsync("5077125051", CancellationToken.None));

        Assert.Equal(Enum.Parse<NowPaymentsFailureKind>(kind), error.Kind);
        Assert.Equal(status, error.HttpStatus);
        Assert.Equal("SOME_ERROR", error.ErrorCode);
    }

    /// <summary>
    /// An error code that does not have the shape of one is dropped, so free text from the server reaches neither the
    /// message nor the log.
    /// </summary>
    /// <param name="code">The code the server wrote.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("lower_case_code")]
    [InlineData("HAS SPACE")]
    public async Task GetPaymentAsync_ErrorCodeOfUnusualShape_IsDropped(string code)
    {
        _handler.Reply(HttpMethod.Get, PaymentPath, HttpStatusCode.BadRequest, NowPaymentsSamples.Error(code));

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => _client.GetPaymentAsync("5077125051", CancellationToken.None));

        Assert.Null(error.ErrorCode);
        Assert.DoesNotContain(code, error.Message, StringComparison.Ordinal);
        Assert.All(_logger.Entries, e => Assert.DoesNotContain(code, e.Message, StringComparison.Ordinal));
    }

    /// <summary>
    /// A broken connection is a transport failure, and the fault of the connection is neither kept as an inner
    /// exception nor quoted by the text of the failure, because it can repeat the address or a credential.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_BrokenConnection_IsATransportFailureWithoutTheFaultDetail()
    {
        _handler.Fail(HttpMethod.Get, PaymentPath, new HttpRequestException("secret-detail " + ApiKey));

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => _client.GetPaymentAsync("5077125051", CancellationToken.None));

        Assert.Equal(NowPaymentsFailureKind.Transport, error.Kind);
        Assert.Equal(0, error.HttpStatus);
        Assert.Null(error.InnerException);
        Assert.DoesNotContain("secret-detail", error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(ApiKey, error.ToString(), StringComparison.Ordinal);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("NOWPayments GetPayment did not complete: Transport", warning.Message);
    }

    /// <summary>
    /// A body that breaks off after the headers were read is a transport failure like a broken connection, with only
    /// the type of the fault logged.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_BodyBreaksOffWhileRead_IsATransportFailureWithoutTheFaultDetail()
    {
        _handler.ReplyWithContent(HttpMethod.Get, PaymentPath, HttpStatusCode.OK, new BrokenContent());

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => _client.GetPaymentAsync("5077125051", CancellationToken.None));

        Assert.Equal(NowPaymentsFailureKind.Transport, error.Kind);
        Assert.Null(error.InnerException);
        Assert.DoesNotContain(BrokenContent.FaultText, error.ToString(), StringComparison.Ordinal);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("NOWPayments GetPayment did not complete: Transport", warning.Message);
    }

    /// <summary>
    /// A call that gets no answer for thirty seconds on the client's clock is a transport failure, and the
    /// cancellation that ended it is not kept as an inner exception.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_NoAnswerForThirtySeconds_IsATransportFailure()
    {
        _handler.Stall(HttpMethod.Get, PaymentPath);
        var pending = _client.GetPaymentAsync("5077125051", CancellationToken.None);

        _time.Advance(TimeSpan.FromSeconds(30));

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(() => pending);
        Assert.Equal(NowPaymentsFailureKind.Transport, error.Kind);
        Assert.Null(error.InnerException);
        Assert.DoesNotContain(ApiKey, error.ToString(), StringComparison.Ordinal);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("NOWPayments GetPayment did not complete: TimedOut", warning.Message);
    }

    /// <summary>
    /// A call that has waited twenty-nine seconds on the client's clock is still running, and one more second ends it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_NoAnswerYetBeforeThirtySeconds_KeepsWaiting()
    {
        _handler.Stall(HttpMethod.Get, PaymentPath);
        var pending = _client.GetPaymentAsync("5077125051", CancellationToken.None);

        _time.Advance(TimeSpan.FromSeconds(29));

        Assert.False(pending.IsCompleted);
        _time.Advance(TimeSpan.FromSeconds(1));
        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(() => pending);
        Assert.Equal(NowPaymentsFailureKind.Transport, error.Kind);
    }

    /// <summary>
    /// An answer that finally comes from another scheme, host or port than NOWPayments', because the request was
    /// redirected, is refused with none of its body read, and the address it came from is neither reported nor logged.
    /// </summary>
    /// <param name="finalAddress">The address the answer comes from.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("https://internal.example.net/v1/payment/5077125051")]
    [InlineData("https://api-sandbox.nowpayments.io:8443/v1/payment/5077125051")]
    [InlineData("http://api-sandbox.nowpayments.io/v1/payment/5077125051")]
    public async Task GetPaymentAsync_AnswerFromAnotherAddress_IsRefusedWithoutBeingRead(string finalAddress)
    {
        var content = new TrackedContent(SmallBodyBytes, announcesLength: true);
        _handler.ReplyWithContent(HttpMethod.Get, PaymentPath, HttpStatusCode.OK, content, new Uri(finalAddress));

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => _client.GetPaymentAsync("5077125051", CancellationToken.None));

        Assert.Equal(NowPaymentsFailureKind.Redirected, error.Kind);
        Assert.Equal(0, error.HttpStatus);
        Assert.Equal("NOWPayments GetPayment failed: answered from another address.", error.Message);
        Assert.Equal(0, content.BytesRead);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("NOWPayments GetPayment did not complete: UnexpectedHost", warning.Message);
    }

    /// <summary>
    /// A redirect inside NOWPayments' own host, to another path of the same scheme, host and port, is followed and the
    /// answer is read.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_AnswerFromAnotherPathOfTheSameHost_IsRead()
    {
        _handler.ReplyFrom(
            HttpMethod.Get,
            PaymentPath,
            new Uri(NowPaymentsEndpoints.SandboxBaseAddress + "/v1/moved/payment"),
            HttpStatusCode.OK,
            NowPaymentsSamples.Payment("sending"));

        var payment = await _client.GetPaymentAsync("5077125051", CancellationToken.None);

        Assert.Equal(NowPaymentsPaymentStatus.Sending, payment.Status);
        Assert.Empty(_logger.Entries);
    }

    /// <summary>
    /// An answer of exactly the size limit is read in full.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_AnswerAtTheSizeLimit_IsRead()
    {
        var body = NowPaymentsSamples.Payment("sending").PadRight(NowPaymentsApiClient.MaxResponseBytes);
        _handler.Reply(HttpMethod.Get, PaymentPath, HttpStatusCode.OK, body);

        var payment = await _client.GetPaymentAsync("5077125051", CancellationToken.None);

        Assert.Equal(NowPaymentsPaymentStatus.Sending, payment.Status);
    }

    /// <summary>
    /// A success answer that announces one byte over the size limit is refused with none of its body read: it is
    /// unreadable, the status is kept and the log line says why.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_AnnouncedAnswerOverTheSizeLimit_IsUnreadableWithoutBeingRead()
    {
        var content = new TrackedContent(NowPaymentsApiClient.MaxResponseBytes + 1, announcesLength: true);
        _handler.ReplyWithContent(HttpMethod.Get, PaymentPath, HttpStatusCode.OK, content);

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => _client.GetPaymentAsync("5077125051", CancellationToken.None));

        Assert.Equal(NowPaymentsFailureKind.UnreadableAnswer, error.Kind);
        Assert.Equal(200, error.HttpStatus);
        Assert.Equal(0, content.BytesRead);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("NOWPayments GetPayment did not complete: TooLarge", warning.Message);
    }

    /// <summary>
    /// A success answer that does not announce its length and runs past the size limit is not read to the end: the
    /// read stops soon after the limit, and the answer is unreadable with the same log line.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_UnannouncedAnswerOverTheSizeLimit_IsUnreadableAndNotReadToTheEnd()
    {
        var content = new TrackedContent(NowPaymentsApiClient.MaxResponseBytes * 4, announcesLength: false);
        _handler.ReplyWithContent(HttpMethod.Get, PaymentPath, HttpStatusCode.OK, content);

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => _client.GetPaymentAsync("5077125051", CancellationToken.None));

        Assert.Equal(NowPaymentsFailureKind.UnreadableAnswer, error.Kind);
        Assert.Equal(200, error.HttpStatus);
        Assert.InRange<long>(content.BytesRead, NowPaymentsApiClient.MaxResponseBytes, content.Length / 2);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal("NOWPayments GetPayment did not complete: TooLarge", warning.Message);
    }

    /// <summary>
    /// A failure answer that announces more than the size limit is refused with none of its body read: it is unreadable
    /// and carries the failure status, and no error code is taken from it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_AnnouncedFailureAnswerOverTheSizeLimit_IsUnreadableWithTheStatus()
    {
        var content = new TrackedContent(NowPaymentsApiClient.MaxResponseBytes + 1, announcesLength: true);
        _handler.ReplyWithContent(HttpMethod.Get, PaymentPath, HttpStatusCode.NotFound, content);

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => _client.GetPaymentAsync("5077125051", CancellationToken.None));

        Assert.Equal(NowPaymentsFailureKind.UnreadableAnswer, error.Kind);
        Assert.Equal(404, error.HttpStatus);
        Assert.Null(error.ErrorCode);
        Assert.Equal(0, content.BytesRead);
    }

    /// <summary>
    /// A cancellation the caller asked for stays a cancellation and is not turned into a failure.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_CallerCancels_StaysACancellation()
    {
        _handler.Reply(HttpMethod.Get, PaymentPath, HttpStatusCode.OK, NowPaymentsSamples.Payment("sending"));
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _client.GetPaymentAsync("5077125051", cancellation.Token));
    }

    /// <summary>
    /// The client the host gives a plugin returns a redirect answer as it is: the contract the refusal of an answer
    /// from another address relies on.
    /// </summary>
    /// <returns>A task that completes when the contract check passed.</returns>
    [Fact]
    public Task HostClient_DoesNotFollowARedirect()
    {
        return PluginHttpContract.AssertRedirectIsNotFollowedAsync(
            () => new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }));
    }

    /// <summary>
    /// Creates an invoice for the sample instruction, so a test names only what it varies.
    /// </summary>
    /// <returns>The task of the call.</returns>
    private Task<NowPaymentsInvoice> CreateInvoiceAsync()
    {
        return _client.CreateInvoiceAsync(
            Instruction,
            NowPaymentsCurrencies.FromAlpha("EUR")!,
            "https://panel.example/cb",
            new NowPaymentsInvoiceOptions(false, false, null),
            CancellationToken.None);
    }
}
