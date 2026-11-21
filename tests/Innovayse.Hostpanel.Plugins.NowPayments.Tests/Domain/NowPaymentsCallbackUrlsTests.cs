using Innovayse.Hostpanel.Plugins.NowPayments.Domain;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Domain;

/// <summary>
/// The notification address is the host's callback base plus the route, or, for a host that states no base, the
/// panel's origin.
/// </summary>
public sealed class NowPaymentsCallbackUrlsTests
{
    /// <summary>
    /// A panel address the fallback is built on.
    /// </summary>
    private static readonly Uri Panel = new("https://panel.example/invoices/5?x=1");

    /// <summary>
    /// With no base, the path and query of the panel address are dropped, and a port is kept.
    /// </summary>
    /// <param name="panel">The panel address.</param>
    /// <param name="expected">The callback address.</param>
    [Theory]
    [InlineData(
        "https://panel.example/invoices/5?x=1",
        "https://panel.example/api/plugins/nowpayments/callback/webhook")]
    [InlineData(
        "https://panel.example:8443/a",
        "https://panel.example:8443/api/plugins/nowpayments/callback/webhook")]
    public void For_WithoutBase_UsesOnlyTheOrigin(string panel, string expected)
    {
        Assert.Equal(expected, NowPaymentsCallbackUrls.For(null, new Uri(panel), "nowpayments", "/webhook"));
    }

    /// <summary>
    /// A stated base wins over the panel address, and a trailing slash is trimmed.
    /// </summary>
    /// <param name="callbackBase">The base the host stated.</param>
    /// <param name="expected">The callback address.</param>
    [Theory]
    [InlineData(
        "https://api.panel.example/api/plugins/nowpayments/callback",
        "https://api.panel.example/api/plugins/nowpayments/callback/webhook")]
    [InlineData(
        "https://api.panel.example/plugins/np/callback/",
        "https://api.panel.example/plugins/np/callback/webhook")]
    public void For_WithBase_AppendsTheRoute(string callbackBase, string expected)
    {
        Assert.Equal(expected, NowPaymentsCallbackUrls.For(callbackBase, Panel, "nowpayments", "/webhook"));
    }

    /// <summary>
    /// A stated base that is not an absolute https address without user info, query or fragment is refused, never
    /// replaced by a guessed address.
    /// </summary>
    /// <param name="callbackBase">The base the host stated.</param>
    [Theory]
    [InlineData("http://panel.example/api/plugins/nowpayments/callback")]
    [InlineData("/api/plugins/nowpayments/callback")]
    [InlineData("")]
    [InlineData("https://user:pass@panel.example/callback")]
    [InlineData("https://panel.example/callback?x=1")]
    [InlineData("https://panel.example/callback#top")]
    public void For_WithBadBase_Throws(string callbackBase)
    {
        Assert.Throws<ArgumentException>(
            () => NowPaymentsCallbackUrls.For(callbackBase, Panel, "nowpayments", "/webhook"));
    }
}
