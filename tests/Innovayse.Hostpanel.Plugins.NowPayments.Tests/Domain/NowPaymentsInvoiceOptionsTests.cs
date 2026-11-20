using Innovayse.Hostpanel.Plugins.NowPayments.Domain;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Domain;

/// <summary>
/// The invoice options: which texts can be sent as the one coin a payer may pay in.
/// </summary>
public sealed class NowPaymentsInvoiceOptionsTests
{
    /// <summary>
    /// A coin code NOWPayments writes, with or without the network in it, is accepted.
    /// </summary>
    /// <param name="code">The code.</param>
    [Theory]
    [InlineData("btc")]
    [InlineData("eth")]
    [InlineData("usdttrc20")]
    [InlineData("usdcsol")]
    [InlineData("ab")]
    [InlineData("abcdefghij0123456789")]
    public void IsPayCurrencyCode_CoinCode_IsAccepted(string code)
    {
        Assert.True(NowPaymentsInvoiceOptions.IsPayCurrencyCode(code));
    }

    /// <summary>
    /// Anything that is not a lower-case ASCII code of 2 to 20 letters and digits is refused, so a value with spaces,
    /// commas or markup never reaches the request.
    /// </summary>
    /// <param name="code">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("b")]
    [InlineData("BTC")]
    [InlineData("btc eth")]
    [InlineData("btc,eth")]
    [InlineData("btc\"")]
    [InlineData("abcdefghij01234567890")]
    [InlineData("btç")]
    public void IsPayCurrencyCode_OtherText_IsRefused(string? code)
    {
        Assert.False(NowPaymentsInvoiceOptions.IsPayCurrencyCode(code));
    }
}
