using System.Globalization;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Domain;

/// <summary>
/// The conversion between the host's minor units and the decimal amounts NOWPayments takes, checked to the minor unit.
/// </summary>
public sealed class NowPaymentsCurrenciesTests
{
    /// <summary>
    /// An amount in cents becomes the exact decimal in dollars.
    /// </summary>
    /// <param name="minor">The amount in minor units.</param>
    /// <param name="expected">The amount in major units.</param>
    [Theory]
    [InlineData(1050L, "10.50")]
    [InlineData(1L, "0.01")]
    [InlineData(100000L, "1000.00")]
    public void ToAmount_TwoDecimalCurrency_IsExact(long minor, string expected)
    {
        var amount = NowPaymentsCurrencies.ToAmount(minor, NowPaymentsCurrencies.FromAlpha("USD")!);

        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), amount);
    }

    /// <summary>
    /// A currency with no decimals keeps whole units.
    /// </summary>
    [Fact]
    public void ToAmount_Yen_HasNoDecimals()
    {
        Assert.Equal(1500m, NowPaymentsCurrencies.ToAmount(1500, NowPaymentsCurrencies.FromAlpha("jpy")!));
    }

    /// <summary>
    /// A zero or negative amount is refused.
    /// </summary>
    /// <param name="minor">The amount in minor units.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(-5L)]
    public void ToAmount_NotPositive_Throws(long minor)
    {
        var usd = NowPaymentsCurrencies.FromAlpha("USD")!;

        Assert.Throws<ArgumentOutOfRangeException>(() => NowPaymentsCurrencies.ToAmount(minor, usd));
    }

    /// <summary>
    /// An amount read back from NOWPayments returns to the same minor units.
    /// </summary>
    [Fact]
    public void ToMinor_RoundTripsToAmount()
    {
        var eur = NowPaymentsCurrencies.FromAlpha("EUR")!;

        Assert.Equal(12345L, NowPaymentsCurrencies.ToMinor(NowPaymentsCurrencies.ToAmount(12345, eur), eur));
        Assert.Equal(1050L, NowPaymentsCurrencies.ToMinor(10.5m, eur));
    }

    /// <summary>
    /// An amount that is not a whole number of minor units is not read, never rounded.
    /// </summary>
    [Fact]
    public void ToMinor_FractionOfAMinorUnit_IsNull()
    {
        var eur = NowPaymentsCurrencies.FromAlpha("EUR")!;
        var jpy = NowPaymentsCurrencies.FromAlpha("JPY")!;

        Assert.Null(NowPaymentsCurrencies.ToMinor(10.505m, eur));
        Assert.Null(NowPaymentsCurrencies.ToMinor(10.5m, jpy));
        Assert.Null(NowPaymentsCurrencies.ToMinor(decimal.MaxValue, eur));
    }

    /// <summary>
    /// A currency is found by its code in any case, and an unknown or missing code finds nothing.
    /// </summary>
    [Fact]
    public void FromAlpha_FindsInAnyCase_AndRefusesUnknown()
    {
        Assert.Equal("840", NowPaymentsCurrencies.FromAlpha("usd")!.Numeric);
        Assert.Null(NowPaymentsCurrencies.FromAlpha("BTC"));
        Assert.Null(NowPaymentsCurrencies.FromAlpha(null));
    }

    /// <summary>
    /// Every offered currency is known to the SDK by both of its codes, with the same minor unit for each.
    /// </summary>
    [Fact]
    public void Supported_Currencies_AreKnownToTheSdkByBothCodes()
    {
        Assert.NotEmpty(NowPaymentsCurrencies.All);
        Assert.All(NowPaymentsCurrencies.All, c => Assert.True(PluginMoney.TryGetMinorUnitDigits(c.Alpha, out _)));
        Assert.All(
            NowPaymentsCurrencies.All,
            c => Assert.Equal(PluginMoney.GetMinorUnitDigits(c.Alpha), PluginMoney.GetMinorUnitDigits(c.Numeric)));
    }
}
