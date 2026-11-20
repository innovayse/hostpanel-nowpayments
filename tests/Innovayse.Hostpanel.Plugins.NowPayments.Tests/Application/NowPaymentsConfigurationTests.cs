using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Configuration;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Application;

/// <summary>
/// Settings: required ones, the safe sandbox default, and what a typo cannot do.
/// </summary>
public sealed class NowPaymentsConfigurationTests
{
    /// <summary>
    /// The sample order.
    /// </summary>
    private static readonly PaymentInstruction Instruction =
        new("INV-1001", 1050, "https://panel.example/return", null, null);

    /// <summary>
    /// A missing API key stops a payment before any call.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoApiKey_Throws()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.ApiKey] = null });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Contains(NowPaymentsConfigKeys.ApiKey, error.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// An empty sandbox switch means sandbox, so a half-configured plugin moves no real coins.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_EmptySandboxSwitch_UsesTheSandbox()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.Sandbox] = " " });
        harness.Handler.Reply(HttpMethod.Post, "/v1/invoice", HttpStatusCode.OK, NowPaymentsSamples.Invoice);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal("api-sandbox.nowpayments.io", harness.Handler.Requests.Single().Host);
    }

    /// <summary>
    /// A sandbox value that is not true or false is refused instead of guessed, so a typo cannot reach live coins.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_UnknownSandboxValue_Throws()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.Sandbox] = "maybe" });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A currency the plugin does not offer never throws out of the property the host reads while listing gateways: it
    /// answers no code, and no invoice currency is accepted.
    /// </summary>
    [Fact]
    public void CurrencyCode_UnknownCurrency_AnswersNothingAndAcceptsNoCurrency()
    {
        var unknown = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.Currency] = "BTC" });

        Assert.Equal(string.Empty, unknown.Gateway.CurrencyCode);
        Assert.False(unknown.Gateway.AcceptsCurrency("840"));
        Assert.False(unknown.Gateway.AcceptsCurrency(string.Empty));
    }

    /// <summary>
    /// A missing currency defaults to US dollars, and only that currency is accepted.
    /// </summary>
    [Fact]
    public void AcceptsCurrency_MissingCurrency_AcceptsOnlyUsDollars()
    {
        var missing = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.Currency] = null });

        Assert.Equal("840", missing.Gateway.CurrencyCode);
        Assert.True(missing.Gateway.AcceptsCurrency("840"));
        Assert.False(missing.Gateway.AcceptsCurrency("978"));
    }

    /// <summary>
    /// A payment cannot be started while the currency setting names a currency the plugin does not offer, and the
    /// message names the setting.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_UnknownCurrency_Throws()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.Currency] = "BTC" });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Contains("BTC", error.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// An invoice setting that cannot be read is refused before any call, and the message names the setting.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="value">The unusable value.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(NowPaymentsConfigKeys.FixedRate, "maybe")]
    [InlineData(NowPaymentsConfigKeys.FeePaidByUser, "yes")]
    [InlineData(NowPaymentsConfigKeys.PayCurrency, "b")]
    [InlineData(NowPaymentsConfigKeys.PayCurrency, "bit coin")]
    [InlineData(NowPaymentsConfigKeys.PayCurrency, "btc,eth")]
    public async Task CreatePaymentAsync_UnreadableInvoiceSetting_Throws(string key, string value)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [key] = value });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Contains(key, error.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }
}
