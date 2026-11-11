using Innovayse.Hostpanel.Plugins.NowPayments.Domain;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Domain;

/// <summary>Only https addresses on the NOWPayments domain are followed.</summary>
public class NowPaymentsHostsTests
{
    /// <summary>NOWPayments addresses, the sandbox included, are accepted.</summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData("https://nowpayments.io/payment/?iid=1")]
    [InlineData("https://sandbox.nowpayments.io/payment/?iid=1")]
    [InlineData("https://NOWPAYMENTS.IO/payment")]
    public void IsNowPaymentsHttpsUrl_NowPaymentsAddress_IsTrue(string url)
    {
        Assert.True(NowPaymentsHosts.IsNowPaymentsHttpsUrl(url));
    }

    /// <summary>Plain http, look-alike hosts, relative and missing addresses are refused.</summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData("http://nowpayments.io/payment")]
    [InlineData("https://evilnowpayments.io/payment")]
    [InlineData("https://nowpayments.io.evil.example/payment")]
    [InlineData("https://example.com/nowpayments.io")]
    [InlineData("/payment/?iid=1")]
    [InlineData("")]
    [InlineData(null)]
    public void IsNowPaymentsHttpsUrl_OtherAddress_IsFalse(string? url)
    {
        Assert.False(NowPaymentsHosts.IsNowPaymentsHttpsUrl(url));
    }
}
