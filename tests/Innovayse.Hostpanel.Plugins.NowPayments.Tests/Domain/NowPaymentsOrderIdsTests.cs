using Innovayse.Hostpanel.Plugins.NowPayments.Domain;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Domain;

/// <summary>
/// Which order numbers fit the plugin store's key rules.
/// </summary>
public sealed class NowPaymentsOrderIdsTests
{
    /// <summary>
    /// Letters, digits and the four allowed marks up to the length limit are valid.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    [Theory]
    [InlineData("INV-1001")]
    [InlineData("a.b_c:d-9")]
    [InlineData("1")]
    public void IsValid_KeyCharacters_IsTrue(string orderNumber)
    {
        Assert.True(NowPaymentsOrderIds.IsValid(orderNumber));
    }

    /// <summary>
    /// Empty, missing, spaced, non-ASCII and too long order numbers are invalid.
    /// </summary>
    [Fact]
    public void IsValid_Others_IsFalse()
    {
        Assert.False(NowPaymentsOrderIds.IsValid(null));
        Assert.False(NowPaymentsOrderIds.IsValid(string.Empty));
        Assert.False(NowPaymentsOrderIds.IsValid("INV 1"));
        Assert.False(NowPaymentsOrderIds.IsValid("INV/1"));
        Assert.False(NowPaymentsOrderIds.IsValid("Х"));
        Assert.False(NowPaymentsOrderIds.IsValid(new string('a', NowPaymentsOrderIds.MaxLength + 1)));
        Assert.True(NowPaymentsOrderIds.IsValid(new string('a', NowPaymentsOrderIds.MaxLength)));
    }
}
