using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Configuration;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Application;

/// <summary>
/// The status the admin's Test Connection reads: it makes a real authenticated call, so wrong keys never show healthy.
/// </summary>
public sealed class NowPaymentsConnectionStatusTests
{
    /// <summary>
    /// The authenticated probe path.
    /// </summary>
    private const string ProbePath = "/v1/merchant/coins";

    /// <summary>
    /// A key NOWPayments accepts, with the IPN secret saved, is healthy, and the call carries the key.
    /// </summary>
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

    /// <summary>
    /// A refused key is not healthy, and the detail names no key and no vendor text.
    /// </summary>
    /// <param name="httpStatus">The status NOWPayments answers.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(403)]
    public async Task GetStatusAsync_RejectedKey_IsUnavailable(int httpStatus)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            ProbePath,
            (HttpStatusCode)httpStatus,
            NowPaymentsSamples.Error("INVALID_API_KEY", "bad key " + GatewayHarness.ApiKey));

        var report = await ((IPluginStatus)harness.Gateway).GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains("rejected", report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ApiKey, report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("bad key", report.Detail, StringComparison.Ordinal);
    }

    /// <summary>
    /// An outage at NOWPayments, a limit or an answer from elsewhere is not healthy either, and is not read as a
    /// rejected key.
    /// </summary>
    /// <param name="httpStatus">The status NOWPayments answers.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(502)]
    [InlineData(503)]
    public async Task GetStatusAsync_Outage_IsUnavailableAndNotARejectedKey(int httpStatus)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, ProbePath, (HttpStatusCode)httpStatus, "<html>down</html>");

        var report = await ((IPluginStatus)harness.Gateway).GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.DoesNotContain("rejected", report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("down", report.Detail, StringComparison.Ordinal);
    }

    /// <summary>
    /// A probe that gets no answer for thirty seconds on the gateway's clock is unavailable, not a rejected key.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_NoAnswerForThirtySeconds_IsUnavailableAndNotARejectedKey()
    {
        var time = new FakeTimeProvider();
        var harness = new GatewayHarness(time: time);
        harness.Handler.Stall(HttpMethod.Get, ProbePath);
        var pending = ((IPluginStatus)harness.Gateway).GetStatusAsync(CancellationToken.None);

        time.Advance(TimeSpan.FromSeconds(30));

        var report = await pending;
        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.DoesNotContain("rejected", report.Detail, StringComparison.Ordinal);
        Assert.Contains(
            harness.Logger.Entries,
            e => e.Level == LogLevel.Warning && e.Message.Contains("timed out", StringComparison.Ordinal));
    }

    /// <summary>
    /// A missing API key, or a sandbox switch that is not understood, is unavailable and makes no call.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_BrokenSettings_AreUnavailableWithoutACall()
    {
        var noKey = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.ApiKey] = null });
        var badSwitch = new GatewayHarness(
            new Dictionary<string, string?> { [NowPaymentsConfigKeys.Sandbox] = "maybe" });

        var noKeyReport = await ((IPluginStatus)noKey.Gateway).GetStatusAsync(CancellationToken.None);
        var badSwitchReport = await ((IPluginStatus)badSwitch.Gateway).GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, noKeyReport.Health);
        Assert.Equal(PluginHealth.Unavailable, badSwitchReport.Health);
        Assert.Empty(noKey.Handler.Requests);
        Assert.Empty(badSwitch.Handler.Requests);
    }

    /// <summary>
    /// A working key without an IPN secret is degraded, because payments could start but never be confirmed.
    /// </summary>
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
