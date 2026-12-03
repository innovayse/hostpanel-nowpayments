using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Configuration;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Exceptions;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Application;

/// <summary>
/// Starting a payment: the invoice request, the redirect and what is refused.
/// </summary>
public sealed class NowPaymentsCreatePaymentTests
{
    /// <summary>
    /// The invoice path.
    /// </summary>
    private const string InvoicePath = "/v1/invoice";

    /// <summary>
    /// A payment of 10.50 for the sample order, returning to the panel.
    /// </summary>
    private static readonly PaymentInstruction Instruction =
        new("INV-1001", 1050, "https://panel.example/invoices/5/return", "Hosting plan", "en");

    /// <summary>
    /// The invoice carries the amount, the currency, the order number, the return addresses and the notification
    /// address, with the API key in the header.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SendsTheInvoiceAndRedirectsToTheHostedPage()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, NowPaymentsSamples.Invoice);

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal("INV-1001", session.GatewayOrderId);
        Assert.Equal(NowPaymentsSamples.InvoiceUrl, session.RedirectUrl);
        var sent = harness.Handler.Requests.Single();
        Assert.Equal("api-sandbox.nowpayments.io", sent.Host);
        Assert.Equal(GatewayHarness.ApiKey, sent.Headers["x-api-key"]);
        using var body = JsonDocument.Parse(sent.Body);
        var root = body.RootElement;
        Assert.Equal(10.5m, root.GetProperty("price_amount").GetDecimal());
        Assert.Equal("usd", root.GetProperty("price_currency").GetString());
        Assert.Equal("INV-1001", root.GetProperty("order_id").GetString());
        Assert.Equal("Hosting plan", root.GetProperty("order_description").GetString());
        Assert.Equal(
            "https://panel.example/api/plugins/nowpayments/callback/webhook",
            root.GetProperty("ipn_callback_url").GetString());
        Assert.Equal(Instruction.ReturnUrl, root.GetProperty("success_url").GetString());
        Assert.Equal(Instruction.ReturnUrl, root.GetProperty("cancel_url").GetString());
        Assert.Equal(Instruction.ReturnUrl, root.GetProperty("partially_paid_url").GetString());
    }

    /// <summary>
    /// With the sandbox switch off the live host is called.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SandboxOff_CallsTheLiveHost()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [NowPaymentsConfigKeys.Sandbox] = "false" });
        harness.Handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, NowPaymentsSamples.LiveInvoice);

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(NowPaymentsSamples.LiveInvoiceUrl, session.RedirectUrl);
        Assert.Equal("api.nowpayments.io", harness.Handler.Requests.Single().Host);
    }

    /// <summary>
    /// A host that states its callback base is believed: the notification address is the base plus the route, with a
    /// trailing slash trimmed, whatever the return address is.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WithCallbackBaseUrl_BuildsTheNotificationAddressOnIt()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, NowPaymentsSamples.Invoice);

        await harness.Gateway.CreatePaymentAsync(
            Instruction with { CallbackBaseUrl = "https://api.panel.example/api/plugins/nowpayments/callback/" },
            CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        Assert.Equal(
            "https://api.panel.example/api/plugins/nowpayments/callback/webhook",
            body.RootElement.GetProperty("ipn_callback_url").GetString());
    }

    /// <summary>
    /// A callback base that is not an absolute https address is refused before any call, never guessed around.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_HttpCallbackBaseUrl_IsRefused()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(
                Instruction with { CallbackBaseUrl = "http://panel.example/api/plugins/nowpayments/callback" },
                CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A blank description is left out of the invoice.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_BlankDescription_IsOmitted()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, NowPaymentsSamples.Invoice);

        await harness.Gateway.CreatePaymentAsync(Instruction with { Description = "  " }, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        Assert.False(body.RootElement.TryGetProperty("order_description", out _));
    }

    /// <summary>
    /// A return address that is not absolute https is refused before any call.
    /// </summary>
    /// <param name="returnUrl">The return address.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("http://panel.example/return")]
    [InlineData("/return")]
    public async Task CreatePaymentAsync_NonHttpsReturnUrl_IsRefused(string returnUrl)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(
                Instruction with { ReturnUrl = returnUrl }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// An order number that cannot be a store key is refused before any call.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_UnusableOrderNumber_IsRefused()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(
                Instruction with { OrderNumber = "INV 1/2" }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// An invoice page on a foreign host is never handed to the host.
    /// </summary>
    /// <param name="url">The page NOWPayments names.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("https://evil.example/payment/?iid=1")]
    [InlineData("http://sandbox.nowpayments.io/payment/?iid=1")]
    [InlineData("https://nowpayments.io/payment/?iid=1")]
    [InlineData("")]
    public async Task CreatePaymentAsync_ForeignInvoiceUrl_IsRefused(string url)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post, InvoicePath, HttpStatusCode.OK, "{\"id\":\"1\",\"invoice_url\":\"" + url + "\"}");

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(NowPaymentsFailureKind.UnreadableAnswer, error.Kind);
    }

    /// <summary>
    /// In live mode the sandbox invoice page is refused, so a payer is never sent to the page of the other
    /// environment.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SandboxPageInLiveMode_IsRefused()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [NowPaymentsConfigKeys.Sandbox] = "false" });
        harness.Handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, NowPaymentsSamples.Invoice);

        await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));
    }

    /// <summary>
    /// A refusal by NOWPayments is raised with its status and code, and the message and the log carry no key and no
    /// body.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_Refusal_RaisesWithoutLeaking()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post,
            InvoicePath,
            HttpStatusCode.Forbidden,
            NowPaymentsSamples.Error("INVALID_API_KEY", "Invalid api key " + GatewayHarness.ApiKey));

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(NowPaymentsFailureKind.Refused, error.Kind);
        Assert.Equal(403, error.HttpStatus);
        Assert.Equal("INVALID_API_KEY", error.ErrorCode);
        Assert.DoesNotContain(GatewayHarness.ApiKey, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Invalid api key", error.Message, StringComparison.Ordinal);
        Assert.All(
            harness.Logger.Entries,
            e => Assert.DoesNotContain(GatewayHarness.ApiKey, e.Message, StringComparison.Ordinal));
    }

    /// <summary>
    /// With no invoice setting saved the invoice leaves the rate, the fees and the coin to NOWPayments: none of the
    /// three is sent.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoInvoiceSettings_SendsNoneOfThem()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, NowPaymentsSamples.Invoice);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        Assert.False(body.RootElement.TryGetProperty("is_fixed_rate", out _));
        Assert.False(body.RootElement.TryGetProperty("is_fee_paid_by_user", out _));
        Assert.False(body.RootElement.TryGetProperty("pay_currency", out _));
    }

    /// <summary>
    /// The fixed rate, the fees paid by the payer and the one coin are sent when the merchant turned them on, the coin
    /// in lower case.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_InvoiceSettings_AreSentWithTheInvoice()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?>
            {
                [NowPaymentsConfigKeys.FixedRate] = "true",
                [NowPaymentsConfigKeys.FeePaidByUser] = "TRUE",
                [NowPaymentsConfigKeys.PayCurrency] = " USDTTRC20 ",
            });
        harness.Handler.Reply(HttpMethod.Get, "/v1/min-amount", HttpStatusCode.OK, "{\"fiat_equivalent\":1}");
        harness.Handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, NowPaymentsSamples.Invoice);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single(r => r.Method == HttpMethod.Post).Body);
        Assert.True(body.RootElement.GetProperty("is_fixed_rate").GetBoolean());
        Assert.True(body.RootElement.GetProperty("is_fee_paid_by_user").GetBoolean());
        Assert.Equal("usdttrc20", body.RootElement.GetProperty("pay_currency").GetString());
    }

    /// <summary>
    /// A switch saved as false is the same as one never saved: it is not sent.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SwitchesSavedAsFalse_AreNotSent()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?>
            {
                [NowPaymentsConfigKeys.FixedRate] = "false",
                [NowPaymentsConfigKeys.FeePaidByUser] = "false",
            });
        harness.Handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, NowPaymentsSamples.Invoice);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        Assert.False(body.RootElement.TryGetProperty("is_fixed_rate", out _));
        Assert.False(body.RootElement.TryGetProperty("is_fee_paid_by_user", out _));
    }

    /// <summary>
    /// The gateway prices in the configured currency and reports its numeric code to the host.
    /// </summary>
    [Fact]
    public void CurrencyCode_IsTheConfiguredCurrencyNumericCode()
    {
        var euro = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.Currency] = "eur" });

        Assert.Equal("978", euro.Gateway.CurrencyCode);
        Assert.Equal("840", new GatewayHarness().Gateway.CurrencyCode);
    }
}
