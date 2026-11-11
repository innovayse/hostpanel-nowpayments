using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Application;

/// <summary>
/// The status the admin's Test Connection reads: it makes a real authenticated call, so wrong keys never show healthy.
/// </summary>
public class NowPaymentsConnectionStatusTests
{
    /// <summary>The authenticated probe path.</summary>
    private const string ProbePath = "/v1/merchant/coins";

    /// <summary>A key NOWPayments accepts, with the IPN secret saved, is healthy, and the call carries the key.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_AcceptedKey_IsHealthy()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, ProbePath, HttpStatusCode.OK, """{"selectedCurrencies":["btc"]}""");

        var report = await ((IPluginStatus)harness.Gateway).GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Healthy, report.Health);
        var sent = harness.Handler.Requests.Single();
        Assert.Equal(ProbePath, sent.Path);
        Assert.Equal(GatewayHarness.ApiKey, sent.Headers["x-api-key"]);
        Assert.Equal("api-sandbox.nowpayments.io", sent.Host);
    }

    /// <summary>A rejected key is not healthy, and the detail names no key and no vendor text.</summary>
    /// <param name="httpStatus">The status NOWPayments answers.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    public async Task GetStatusAsync_RejectedKey_IsUnavailable(int httpStatus)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, ProbePath, (HttpStatusCode)httpStatus, """{"code":"INVALID_API_KEY","message":"bad key test-api-key-VALUE"}""");

        var report = await ((IPluginStatus)harness.Gateway).GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains("rejected", report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ApiKey, report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("bad key", report.Detail, StringComparison.Ordinal);
    }

    /// <summary>An outage at NOWPayments is not healthy either.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_Outage_IsUnavailable()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, ProbePath, HttpStatusCode.BadGateway, "<html>down</html>");

        var report = await ((IPluginStatus)harness.Gateway).GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.DoesNotContain("down", report.Detail, StringComparison.Ordinal);
    }

    /// <summary>A missing API key, or a sandbox switch that is not understood, is unavailable and makes no call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_BrokenSettings_AreUnavailableWithoutACall()
    {
        var noKey = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.ApiKey] = null });
        var badSwitch = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.Sandbox] = "maybe" });

        Assert.Equal(PluginHealth.Unavailable, (await ((IPluginStatus)noKey.Gateway).GetStatusAsync(CancellationToken.None)).Health);
        Assert.Equal(PluginHealth.Unavailable, (await ((IPluginStatus)badSwitch.Gateway).GetStatusAsync(CancellationToken.None)).Health);
        Assert.Empty(noKey.Handler.Requests);
        Assert.Empty(badSwitch.Handler.Requests);
    }

    /// <summary>A working key without an IPN secret is degraded, because payments could start but never be confirmed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_NoIpnSecret_IsDegraded()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.IpnSecret] = null });
        harness.Handler.Reply(HttpMethod.Get, ProbePath, HttpStatusCode.OK, "{}");

        var report = await ((IPluginStatus)harness.Gateway).GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Degraded, report.Health);
    }
}
