using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Configuration;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Application;

/// <summary>Settings: required ones, the safe sandbox default, and what a typo cannot do.</summary>
public class NowPaymentsConfigurationTests
{
    /// <summary>The sample order.</summary>
    private static readonly PaymentInstruction Instruction =
        new("INV-1001", 1050, "https://panel.example/return", null, null);

    /// <summary>A missing API key stops a payment before any call.</summary>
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

    /// <summary>An empty sandbox switch means sandbox, so a half-configured plugin moves no real coins.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_EmptySandboxSwitch_UsesTheSandbox()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.Sandbox] = " " });
        harness.Handler.Reply(HttpMethod.Post, "/v1/invoice", HttpStatusCode.OK, NowPaymentsSamples.Invoice);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal("api-sandbox.nowpayments.io", harness.Handler.Requests.Single().Host);
    }

    /// <summary>A sandbox value that is not true or false is refused instead of guessed, so a typo cannot reach live coins.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_UnknownSandboxValue_Throws()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.Sandbox] = "maybe" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A currency the plugin does not offer is refused, and a missing one defaults to US dollars.</summary>
    [Fact]
    public void CurrencyCode_UnknownCurrencyThrows_MissingDefaultsToUsd()
    {
        var unknown = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.Currency] = "BTC" });
        var missing = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.Currency] = null });

        Assert.Throws<InvalidOperationException>(() => unknown.Gateway.CurrencyCode);
        Assert.Equal("840", missing.Gateway.CurrencyCode);
    }

    /// <summary>The options never print the key.</summary>
    [Fact]
    public void ClientOptions_ToString_HidesTheKey()
    {
        var options = new NowPaymentsClientOptions(Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums.NowPaymentsMode.Live, "secret-key-VALUE");

        Assert.DoesNotContain("secret-key-VALUE", options.ToString(), StringComparison.Ordinal);
    }
}
