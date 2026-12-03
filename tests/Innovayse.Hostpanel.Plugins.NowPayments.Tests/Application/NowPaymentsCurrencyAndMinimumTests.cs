using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Configuration;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Application;

/// <summary>
/// The invoice currency the host states, and the check of the amount against the smallest payment of a fixed coin.
/// </summary>
public sealed class NowPaymentsCurrencyAndMinimumTests
{
    /// <summary>
    /// The invoice path.
    /// </summary>
    private const string InvoicePath = "/v1/invoice";

    /// <summary>
    /// The minimum amount path.
    /// </summary>
    private const string MinimumPath = "/v1/min-amount";

    /// <summary>
    /// A payment of 10.50 for the sample order, stated in euros.
    /// </summary>
    private static readonly PaymentInstruction Euros =
        new("INV-1001", 1050, "https://panel.example/return", null, null) { Currency = "978" };

    /// <summary>
    /// A payment of 10.50 in the configured currency, as an older host sends it.
    /// </summary>
    private static readonly PaymentInstruction Plain =
        new("INV-1001", 1050, "https://panel.example/return", null, null);

    /// <summary>
    /// Builds a harness with the settings given.
    /// </summary>
    /// <param name="settings">Key and value pairs.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness With(params (string Key, string Value)[] settings)
    {
        return new GatewayHarness(settings.ToDictionary(s => s.Key, s => (string?)s.Value));
    }

    /// <summary>
    /// With the setting off only the configured currency is accepted, and a stated other currency is refused.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_OtherCurrencyWhileOff_IsRefused()
    {
        var harness = With();

        Assert.False(harness.Gateway.AcceptsCurrency("978"));
        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(Euros, CancellationToken.None));
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// With the setting on every offered currency is accepted and the invoice is priced in the stated one.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_OtherCurrencyWhileOn_PricesTheInvoiceInIt()
    {
        var harness = With((NowPaymentsConfigKeys.AcceptAnyCurrency, "true"));
        harness.Handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, NowPaymentsSamples.Invoice);

        Assert.True(harness.Gateway.AcceptsCurrency("978"));
        Assert.True(harness.Gateway.AcceptsCurrency("840"));
        Assert.False(harness.Gateway.AcceptsCurrency("999"));
        await harness.Gateway.CreatePaymentAsync(Euros, CancellationToken.None);

        Assert.Contains("\"price_currency\":\"eur\"", harness.Handler.Requests.Single().Body, StringComparison.Ordinal);
    }

    /// <summary>
    /// A host that states no currency is charged in the configured one, and an unreadable setting counts as off.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoStatedCurrency_UsesTheConfiguredOne()
    {
        var harness = With((NowPaymentsConfigKeys.AcceptAnyCurrency, "perhaps"));
        harness.Handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, NowPaymentsSamples.Invoice);

        Assert.False(harness.Gateway.AcceptsCurrency("978"));
        await harness.Gateway.CreatePaymentAsync(Plain, CancellationToken.None);

        Assert.Contains("\"price_currency\":\"usd\"", harness.Handler.Requests.Single().Body, StringComparison.Ordinal);
    }

    /// <summary>
    /// Without a fixed coin the minimum is not asked for, because it depends on the coin the payer picks.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoFixedCoin_DoesNotAskForTheMinimum()
    {
        var harness = With();
        harness.Handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, NowPaymentsSamples.Invoice);

        await harness.Gateway.CreatePaymentAsync(Plain, CancellationToken.None);

        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, MinimumPath));
    }

    /// <summary>
    /// An amount below the minimum of the fixed coin is refused before an invoice is created, and the message names
    /// the coin and the minimum.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_BelowTheMinimum_IsRefusedBeforeTheInvoice()
    {
        var harness = With((NowPaymentsConfigKeys.PayCurrency, "btc"));
        harness.Handler.Reply(
            HttpMethod.Get, MinimumPath, HttpStatusCode.OK, "{\"min_amount\":0.0001,\"fiat_equivalent\":12.34}");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Plain, CancellationToken.None));

        Assert.Contains("btc", error.Message, StringComparison.Ordinal);
        Assert.Contains("12.34", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, InvoicePath));
    }

    /// <summary>
    /// An amount at or above the minimum goes on to create the invoice.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_AtTheMinimum_CreatesTheInvoice()
    {
        var harness = With((NowPaymentsConfigKeys.PayCurrency, "btc"));
        harness.Handler.Reply(
            HttpMethod.Get, MinimumPath, HttpStatusCode.OK, "{\"min_amount\":0.0001,\"fiat_equivalent\":10.5}");
        harness.Handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, NowPaymentsSamples.Invoice);

        await harness.Gateway.CreatePaymentAsync(Plain, CancellationToken.None);

        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, InvoicePath));
    }

    /// <summary>
    /// A minimum that cannot be read, or that NOWPayments does not give, never blocks an invoice: the check is
    /// advisory.
    /// </summary>
    /// <param name="status">The status of the minimum answer.</param>
    /// <param name="body">The body of the minimum answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "{\"status\":false,\"code\":\"BAD_REQUEST\"}")]
    [InlineData(HttpStatusCode.OK, "{\"min_amount\":0.0001}")]
    [InlineData(HttpStatusCode.OK, "not json")]
    public async Task CreatePaymentAsync_MinimumUnavailable_StillCreatesTheInvoice(HttpStatusCode status, string body)
    {
        var harness = With((NowPaymentsConfigKeys.PayCurrency, "btc"));
        harness.Handler.Reply(HttpMethod.Get, MinimumPath, status, body);
        harness.Handler.Reply(HttpMethod.Post, InvoicePath, HttpStatusCode.OK, NowPaymentsSamples.Invoice);

        await harness.Gateway.CreatePaymentAsync(Plain, CancellationToken.None);

        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, InvoicePath));
    }
}
