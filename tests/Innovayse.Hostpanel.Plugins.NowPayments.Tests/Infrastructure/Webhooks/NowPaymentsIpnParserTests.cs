using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Infrastructure.Webhooks;

/// <summary>
/// Reading the payment out of a notification body.
/// </summary>
public sealed class NowPaymentsIpnParserTests
{
    /// <summary>
    /// The update time member every usable body carries.
    /// </summary>
    private const string UpdatedAt = "\"updated_at\":\"2026-01-01T12:00:00Z\"";

    /// <summary>
    /// The members of a usable body except the update time, which the bodies below add or change.
    /// </summary>
    private const string Usable = "{\"payment_id\":1,\"order_id\":\"INV-1\",\"payment_status\":\"waiting\",";

    /// <summary>
    /// The parser under test.
    /// </summary>
    private readonly NowPaymentsIpnParser _parser = new();

    /// <summary>
    /// A notification yields the order, the payment id, the status, the invoiced amount and currency, and the update
    /// time.
    /// </summary>
    [Fact]
    public void Parse_Notification_ReadsThePayment()
    {
        var payment = _parser.Parse(NowPaymentsSamples.Payment("partially_paid"));

        Assert.NotNull(payment);
        Assert.Equal(NowPaymentsSamples.OrderId, payment.OrderId);
        Assert.Equal(NowPaymentsSamples.PaymentId, payment.PaymentId);
        Assert.Equal(NowPaymentsPaymentStatus.PartiallyPaid, payment.Status);
        Assert.Equal(10.5m, payment.PriceAmount);
        Assert.Equal("USD", payment.PriceCurrency);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero), payment.UpdatedAt);
    }

    /// <summary>
    /// Ids and the amount may arrive as strings; a status word added later reads as unknown.
    /// </summary>
    [Fact]
    public void Parse_StringIdsAndUnknownStatus_AreTolerated()
    {
        const string Body = "{\"payment_id\":\"77\",\"order_id\":\"INV-2\",\"payment_status\":\"settled\","
            + "\"price_amount\":\"3.25\",\"price_currency\":\"eur\"," + UpdatedAt + "}";

        var payment = _parser.Parse(Body);

        Assert.NotNull(payment);
        Assert.Equal("77", payment.PaymentId);
        Assert.Equal(3.25m, payment.PriceAmount);
        Assert.Equal(NowPaymentsPaymentStatus.Unknown, payment.Status);
        Assert.Equal("settled", payment.RawStatus);
    }

    /// <summary>
    /// A body missing the payment id, the order, a valid order number or the update time is not a payment the plugin
    /// can use.
    /// </summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("{\"order_id\":\"INV-1\",\"payment_status\":\"waiting\"," + UpdatedAt + "}")]
    [InlineData("{\"payment_id\":1,\"payment_status\":\"waiting\"," + UpdatedAt + "}")]
    [InlineData("{\"payment_id\":1,\"order_id\":\"bad id\",\"payment_status\":\"waiting\"," + UpdatedAt + "}")]
    [InlineData("{\"payment_id\":1,\"order_id\":\"INV-1\",\"payment_status\":\"waiting\"}")]
    [InlineData(Usable + "\"updated_at\":\"yesterday\"}")]
    [InlineData("{\"payment_id\":\"12ab\",\"order_id\":\"INV-1\",\"payment_status\":\"waiting\"," + UpdatedAt + "}")]
    [InlineData("{\"payment_id\":true,\"order_id\":\"INV-1\",\"payment_status\":\"waiting\"," + UpdatedAt + "}")]
    [InlineData("{\"payment_id\":1,\"order_id\":\"INV-1\"," + UpdatedAt + "}")]
    [InlineData("{\"payment_id\":1,\"order_id\":\"INV-1\",\"payment_status\":\"FINISHED\"," + UpdatedAt + "}")]
    [InlineData("{\"payment_id\":1,\"order_id\":\"INV-1\",\"payment_status\":\"a;b\"," + UpdatedAt + "}")]
    [InlineData(Usable + "\"price_currency\":\"us;d\"," + UpdatedAt + "}")]
    [InlineData("not json")]
    [InlineData("null")]
    public void Parse_Unusable_IsNull(string body)
    {
        Assert.Null(_parser.Parse(body));
    }
}
