using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Domain;

/// <summary>
/// Only the https invoice page of the current environment is followed.
/// </summary>
public sealed class NowPaymentsHostsTests
{
    /// <summary>
    /// The live page is accepted in live mode, the sandbox page in sandbox mode.
    /// </summary>
    [Fact]
    public void IsInvoiceUrl_PageOfTheCurrentEnvironment_IsTrue()
    {
        Assert.True(NowPaymentsHosts.IsInvoiceUrl("https://nowpayments.io/payment/?iid=1", NowPaymentsMode.Live));
        Assert.True(NowPaymentsHosts.IsInvoiceUrl("https://NOWPAYMENTS.IO/payment", NowPaymentsMode.Live));
        Assert.True(
            NowPaymentsHosts.IsInvoiceUrl("https://sandbox.nowpayments.io/payment/?iid=1", NowPaymentsMode.Sandbox));
    }

    /// <summary>
    /// The page of the other environment is refused, so a sandbox key never sends a payer to the live page or the
    /// reverse.
    /// </summary>
    [Fact]
    public void IsInvoiceUrl_PageOfTheOtherEnvironment_IsFalse()
    {
        Assert.False(NowPaymentsHosts.IsInvoiceUrl("https://nowpayments.io/payment/?iid=1", NowPaymentsMode.Sandbox));
        Assert.False(
            NowPaymentsHosts.IsInvoiceUrl("https://sandbox.nowpayments.io/payment/?iid=1", NowPaymentsMode.Live));
    }

    /// <summary>
    /// Plain http, look-alike and other subdomains, relative and missing addresses are refused.
    /// </summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData("http://nowpayments.io/payment")]
    [InlineData("https://evilnowpayments.io/payment")]
    [InlineData("https://nowpayments.io.evil.example/payment")]
    [InlineData("https://api.nowpayments.io/payment")]
    [InlineData("https://example.com/nowpayments.io")]
    [InlineData("/payment/?iid=1")]
    [InlineData("")]
    [InlineData(null)]
    public void IsInvoiceUrl_OtherAddress_IsFalse(string? url)
    {
        Assert.False(NowPaymentsHosts.IsInvoiceUrl(url, NowPaymentsMode.Live));
    }

    /// <summary>
    /// An undefined mode is refused.
    /// </summary>
    [Fact]
    public void IsInvoiceUrl_UndefinedMode_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => NowPaymentsHosts.IsInvoiceUrl("https://nowpayments.io", (NowPaymentsMode)0));
    }
}
