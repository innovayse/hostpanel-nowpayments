using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Infrastructure;

/// <summary>The API client: authentication, request shape, parsing and what a failure reveals.</summary>
public class NowPaymentsApiClientTests
{
    /// <summary>A payment of 10 euro cents short of 11 euro.</summary>
    private static readonly PaymentInstruction Instruction = new("INV-1", 1090, "https://panel.example/return", "Plan", null);

    /// <summary>Builds a client for the fake NOWPayments.</summary>
    /// <param name="handler">The fake NOWPayments.</param>
    /// <param name="mode">The environment.</param>
    /// <returns>The client.</returns>
    private static NowPaymentsApiClient ClientFor(FakeHttpMessageHandler handler, NowPaymentsMode mode = NowPaymentsMode.Live)
    {
        return new NowPaymentsApiClient(new HttpClient(handler), new NowPaymentsClientOptions(mode, "key-VALUE"), NullLogger.Instance);
    }

    /// <summary>An invoice is posted as JSON with the key header, and the answer is read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateInvoiceAsync_PostsJsonWithTheKey_AndReadsTheAnswer()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, "/v1/invoice", HttpStatusCode.OK, """{"id":4522625843,"invoice_url":"https://nowpayments.io/payment/?iid=4522625843"}""");

        var invoice = await ClientFor(handler).CreateInvoiceAsync(
            Instruction, NowPaymentsCurrencies.FromAlpha("EUR")!, "https://panel.example/api/plugins/nowpayments/callback/webhook", CancellationToken.None);

        Assert.Equal("4522625843", invoice.Id);
        Assert.Equal("https://nowpayments.io/payment/?iid=4522625843", invoice.Url);
        var sent = handler.Requests.Single();
        Assert.Equal("api.nowpayments.io", sent.Host);
        Assert.Equal("key-VALUE", sent.Headers["x-api-key"]);
        Assert.StartsWith("application/json", sent.Headers["Content-Type"], StringComparison.Ordinal);
        Assert.Contains("\"price_amount\":10.9", sent.Body, StringComparison.Ordinal);
        Assert.Contains("\"price_currency\":\"eur\"", sent.Body, StringComparison.Ordinal);
    }

    /// <summary>A payment is read from its own path, and the id is escaped so it cannot change the path.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_ReadsThePayment()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, "/v1/payment/5077125051", HttpStatusCode.OK, NowPaymentsSamples.Payment("sending"));

        var payment = await ClientFor(handler, NowPaymentsMode.Sandbox).GetPaymentAsync("5077125051", CancellationToken.None);

        Assert.Equal(NowPaymentsPaymentStatus.Sending, payment.Status);
        Assert.Equal("api-sandbox.nowpayments.io", handler.Requests.Single().Host);
    }

    /// <summary>A payment answer the plugin cannot use is a failure, not a guess.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_UnusableAnswer_Raises()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, "/v1/payment/1", HttpStatusCode.OK, """{"payment_status":"finished"}""");

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(() => ClientFor(handler).GetPaymentAsync("1", CancellationToken.None));

        Assert.Equal(NowPaymentsApiException.TransportFailure, error.HttpStatus);
    }

    /// <summary>A body that is not JSON on a success status is a failure.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateInvoiceAsync_BodyThatIsNotJson_Raises()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, "/v1/invoice", HttpStatusCode.OK, "<html>maintenance</html>");

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => ClientFor(handler).CreateInvoiceAsync(Instruction, NowPaymentsCurrencies.FromAlpha("EUR")!, "https://panel.example/cb", CancellationToken.None));

        Assert.DoesNotContain("maintenance", error.Message, StringComparison.Ordinal);
    }

    /// <summary>A refusal carries the status and code, and neither the key nor the response text.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateInvoiceAsync_Refusal_CarriesOnlyStatusAndCode()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, "/v1/invoice", HttpStatusCode.BadRequest, """{"code":"AMOUNT_MINIMAL_ERROR","message":"secret detail key-VALUE"}""");

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => ClientFor(handler).CreateInvoiceAsync(Instruction, NowPaymentsCurrencies.FromAlpha("EUR")!, "https://panel.example/cb", CancellationToken.None));

        Assert.Equal(400, error.HttpStatus);
        Assert.Equal("AMOUNT_MINIMAL_ERROR", error.ErrorCode);
        Assert.Equal("NOWPayments create invoice failed: HTTP 400 AMOUNT_MINIMAL_ERROR.", error.Message);
    }

    /// <summary>A caller's own cancellation stays a cancellation and is not turned into a vendor failure.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_CallerCancels_StaysACancellation()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, "/v1/payment/1", HttpStatusCode.OK, NowPaymentsSamples.Payment("sending"));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ClientFor(handler).GetPaymentAsync("1", cancelled.Token));
    }

    /// <summary>The endpoints name the sandbox and live hosts, and an undefined mode is refused.</summary>
    [Fact]
    public void BaseAddress_NamesBothEnvironments_AndRefusesAnUndefinedMode()
    {
        Assert.Equal("https://api-sandbox.nowpayments.io", NowPaymentsEndpoints.BaseAddress(NowPaymentsMode.Sandbox));
        Assert.Equal("https://api.nowpayments.io", NowPaymentsEndpoints.BaseAddress(NowPaymentsMode.Live));
        Assert.Throws<ArgumentOutOfRangeException>(() => NowPaymentsEndpoints.BaseAddress((NowPaymentsMode)0));
        Assert.Equal("/v1/payment/a%2Fb", NowPaymentsEndpoints.Payment("a/b"));
    }
}
