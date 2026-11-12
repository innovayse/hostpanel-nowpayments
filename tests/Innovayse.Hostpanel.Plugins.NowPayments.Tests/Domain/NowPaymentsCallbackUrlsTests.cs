using Innovayse.Hostpanel.Plugins.NowPayments.Domain;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Domain;

/// <summary>
/// The notification address is built on the panel's origin.
/// </summary>
public sealed class NowPaymentsCallbackUrlsTests
{
    /// <summary>
    /// The path and query of the panel address are dropped, and a port is kept.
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
    public void For_UsesOnlyTheOrigin(string panel, string expected)
    {
        Assert.Equal(expected, NowPaymentsCallbackUrls.For(new Uri(panel), "nowpayments", "/webhook"));
    }
}
