using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Infrastructure.Webhooks;

/// <summary>
/// Numbers are written the way JavaScript's <c>JSON.stringify</c> writes them, because that is the text NOWPayments
/// signs.
/// </summary>
public sealed class JavaScriptNumberTests
{
    /// <summary>
    /// Each number gives the text JavaScript gives.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <param name="expected">The JavaScript text.</param>
    [Theory]
    [InlineData(0.0, "0")]
    [InlineData(5.0, "5")]
    [InlineData(100.0, "100")]
    [InlineData(1.1, "1.1")]
    [InlineData(-2.5, "-2.5")]
    [InlineData(0.5, "0.5")]
    [InlineData(165.652609, "165.652609")]
    [InlineData(0.0002, "0.0002")]
    [InlineData(0.000001, "0.000001")]
    [InlineData(1e-7, "1e-7")]
    [InlineData(1.5e-7, "1.5e-7")]
    [InlineData(1e15, "1000000000000000")]
    [InlineData(123456789012345680000.0, "123456789012345680000")]
    [InlineData(1e21, "1e+21")]
    [InlineData(1.2345e25, "1.2345e+25")]
    public void Format_GivesTheJavaScriptText(double value, string expected)
    {
        Assert.Equal(expected, JavaScriptNumber.Format(value));
    }

    /// <summary>
    /// A number that is not finite cannot be written.
    /// </summary>
    [Fact]
    public void Format_NotFinite_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => JavaScriptNumber.Format(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => JavaScriptNumber.Format(double.PositiveInfinity));
    }
}
