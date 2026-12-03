using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Infrastructure;

/// <summary>
/// The endpoints: the host of each environment, the fixed paths and the escaping of a payment id.
/// </summary>
public sealed class NowPaymentsEndpointsTests
{
    /// <summary>
    /// The sandbox and live environments name their own hosts.
    /// </summary>
    [Fact]
    public void BaseAddress_NamesBothEnvironments()
    {
        Assert.Equal("https://api-sandbox.nowpayments.io", NowPaymentsEndpoints.BaseAddress(NowPaymentsMode.Sandbox));
        Assert.Equal("https://api.nowpayments.io", NowPaymentsEndpoints.BaseAddress(NowPaymentsMode.Live));
    }

    /// <summary>
    /// A mode that is not defined has no host and is refused instead of falling back to one.
    /// </summary>
    [Fact]
    public void BaseAddress_UndefinedMode_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NowPaymentsEndpoints.BaseAddress((NowPaymentsMode)0));
    }

    /// <summary>
    /// The fixed paths are the ones NOWPayments documents.
    /// </summary>
    [Fact]
    public void Paths_Constants_AreTheDocumentedOnes()
    {
        Assert.Equal("/v1/invoice", NowPaymentsEndpoints.Invoice);
        Assert.Equal("/v1/merchant/coins", NowPaymentsEndpoints.AuthenticatedProbe);
    }

    /// <summary>
    /// A payment id is escaped so it can never change the path it is placed in.
    /// </summary>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="path">The path it must give.</param>
    [Theory]
    [InlineData("5077125051", "/v1/payment/5077125051")]
    [InlineData("a/b", "/v1/payment/a%2Fb")]
    [InlineData("../x?y=1", "/v1/payment/..%2Fx%3Fy%3D1")]
    public void Payment_Id_IsEscaped(string paymentId, string path)
    {
        Assert.Equal(path, NowPaymentsEndpoints.Payment(paymentId));
    }

    /// <summary>
    /// The minimum amount query names the coin on both sides and the fiat currency in lower case, each escaped.
    /// </summary>
    [Fact]
    public void MinimumAmount_NamesTheCoinAndTheFiatCurrency()
    {
        Assert.Equal(
            "/v1/min-amount?currency_from=btc&currency_to=btc&fiat_equivalent=usd",
            NowPaymentsEndpoints.MinimumAmount("btc", "USD"));
        Assert.Equal(
            "/v1/min-amount?currency_from=a%26b&currency_to=a%26b&fiat_equivalent=eur",
            NowPaymentsEndpoints.MinimumAmount("a&b", "EUR"));
    }
}
