using Innovayse.Hostpanel.Plugins.NowPayments.Domain;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Domain;

/// <summary>
/// Which error codes are let into a log line or an exception message.
/// </summary>
public sealed class NowPaymentsErrorCodesTests
{
    /// <summary>
    /// The code an unknown payment is read by is the generic not found code NOWPayments documents for its
    /// subscriptions, not one documented for the payment read.
    /// </summary>
    [Fact]
    public void PaymentNotFound_Constant_IsTheGenericNotFoundCode()
    {
        Assert.Equal("NOT_FOUND", NowPaymentsErrorCodes.PaymentNotFound);
    }

    /// <summary>
    /// A code of upper case letters, digits and underscores is kept as it is.
    /// </summary>
    /// <param name="code">The code.</param>
    [Theory]
    [InlineData("INVALID_API_KEY")]
    [InlineData("AMOUNT_MINIMAL_ERROR")]
    [InlineData("NOT_FOUND")]
    [InlineData("E404")]
    public void Normalize_WellShapedCode_IsKept(string code)
    {
        Assert.Equal(code, NowPaymentsErrorCodes.Normalize(code));
    }

    /// <summary>
    /// A code that is empty or made of anything else is dropped, so free text from a server never reaches a log.
    /// </summary>
    /// <param name="code">The code; may be <see langword="null"/>.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("invalid_api_key")]
    [InlineData("HAS SPACE")]
    [InlineData("<SCRIPT>")]
    [InlineData("SECRET=ABC")]
    [InlineData("WITH-HYPHEN")]
    public void Normalize_BadlyShapedCode_IsDropped(string? code)
    {
        Assert.Null(NowPaymentsErrorCodes.Normalize(code));
    }

    /// <summary>
    /// A code of 64 characters is kept and one of 65 is dropped.
    /// </summary>
    [Fact]
    public void Normalize_LengthLimit_IsInclusive()
    {
        Assert.NotNull(NowPaymentsErrorCodes.Normalize(new string('A', 64)));
        Assert.Null(NowPaymentsErrorCodes.Normalize(new string('A', 65)));
    }
}
