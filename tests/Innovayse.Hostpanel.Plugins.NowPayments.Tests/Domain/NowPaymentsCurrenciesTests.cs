using Innovayse.Hostpanel.Plugins.NowPayments.Domain;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Domain;

/// <summary>The conversion between the host's minor units and the decimal amounts NOWPayments takes, checked to the minor unit.</summary>
public class NowPaymentsCurrenciesTests
{
    /// <summary>An amount in cents becomes the exact decimal in dollars.</summary>
    /// <param name="minor">The amount in minor units.</param>
    /// <param name="expected">The amount in major units.</param>
    [Theory]
    [InlineData(1050L, "10.50")]
    [InlineData(1L, "0.01")]
    [InlineData(100000L, "1000.00")]
    public void ToAmount_TwoDecimalCurrency_IsExact(long minor, string expected)
    {
        var amount = NowPaymentsCurrencies.ToAmount(minor, NowPaymentsCurrencies.FromAlpha("USD")!);

        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), amount);
    }

    /// <summary>A currency with no decimals keeps whole units.</summary>
    [Fact]
    public void ToAmount_Yen_HasNoDecimals()
    {
        Assert.Equal(1500m, NowPaymentsCurrencies.ToAmount(1500, NowPaymentsCurrencies.FromAlpha("jpy")!));
    }

    /// <summary>A zero or negative amount is refused.</summary>
    /// <param name="minor">The amount in minor units.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(-5L)]
    public void ToAmount_NotPositive_Throws(long minor)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NowPaymentsCurrencies.ToAmount(minor, NowPaymentsCurrencies.FromAlpha("USD")!));
    }

    /// <summary>An amount read back from NOWPayments returns to the same minor units.</summary>
    [Fact]
    public void ToMinor_RoundTripsToAmount()
    {
        var eur = NowPaymentsCurrencies.FromAlpha("EUR")!;

        Assert.Equal(12345L, NowPaymentsCurrencies.ToMinor(NowPaymentsCurrencies.ToAmount(12345, eur), eur));
        Assert.Equal(1051L, NowPaymentsCurrencies.ToMinor(10.505m, eur));
    }

    /// <summary>A currency is found by its code in any case, and an unknown or missing code finds nothing.</summary>
    [Fact]
    public void FromAlpha_FindsInAnyCase_AndRefusesUnknown()
    {
        Assert.Equal("840", NowPaymentsCurrencies.FromAlpha("usd")!.Numeric);
        Assert.Null(NowPaymentsCurrencies.FromAlpha("BTC"));
        Assert.Null(NowPaymentsCurrencies.FromAlpha(null));
    }

    /// <summary>Every offered currency has a distinct code and a three-digit numeric code.</summary>
    [Fact]
    public void All_HasDistinctCodes()
    {
        Assert.Equal(NowPaymentsCurrencies.All.Count, NowPaymentsCurrencies.All.Select(c => c.Alpha).Distinct().Count());
        Assert.All(NowPaymentsCurrencies.All, c => Assert.Matches("^[0-9]{3}$", c.Numeric));
    }
}
