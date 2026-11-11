using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Application;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Application;

/// <summary>How each NOWPayments status maps to the SDK's payment state: only a finished payment is ever paid.</summary>
public class NowPaymentsPaymentStatusMapperTests
{
    /// <summary>Builds a payment of the sample order.</summary>
    /// <param name="status">The status.</param>
    /// <param name="amount">The invoiced amount.</param>
    /// <param name="currency">The invoiced currency.</param>
    /// <returns>The payment.</returns>
    private static NowPaymentsPayment Make(NowPaymentsPaymentStatus status, decimal? amount = 10.5m, string? currency = "USD")
    {
        return new NowPaymentsPayment("INV-1", "42", status, amount, currency, DateTimeOffset.UnixEpoch);
    }

    /// <summary>Every status maps to the state the SDK defines for it.</summary>
    /// <param name="status">The status.</param>
    /// <param name="expected">The state.</param>
    [Theory]
    [InlineData(NowPaymentsPaymentStatus.Waiting, GatewayPaymentState.Pending)]
    [InlineData(NowPaymentsPaymentStatus.Confirming, GatewayPaymentState.Pending)]
    [InlineData(NowPaymentsPaymentStatus.Confirmed, GatewayPaymentState.Pending)]
    [InlineData(NowPaymentsPaymentStatus.Sending, GatewayPaymentState.Pending)]
    [InlineData(NowPaymentsPaymentStatus.PartiallyPaid, GatewayPaymentState.Pending)]
    [InlineData(NowPaymentsPaymentStatus.Unknown, GatewayPaymentState.Pending)]
    [InlineData(NowPaymentsPaymentStatus.Finished, GatewayPaymentState.Paid)]
    [InlineData(NowPaymentsPaymentStatus.Failed, GatewayPaymentState.Declined)]
    [InlineData(NowPaymentsPaymentStatus.Refunded, GatewayPaymentState.Declined)]
    [InlineData(NowPaymentsPaymentStatus.Expired, GatewayPaymentState.Declined)]
    public void Map_EveryStatus_GivesTheDefinedState(NowPaymentsPaymentStatus status, GatewayPaymentState expected)
    {
        Assert.Equal(expected, NowPaymentsPaymentStatusMapper.Map(Make(status)).State);
    }

    /// <summary>A finished payment reports the payment id, the invoiced amount in minor units and the numeric currency.</summary>
    [Fact]
    public void Map_Finished_ReportsTransactionAmountAndCurrency()
    {
        var status = NowPaymentsPaymentStatusMapper.Map(Make(NowPaymentsPaymentStatus.Finished));

        Assert.Equal("42", status.TransactionId);
        Assert.Equal(1050L, status.AmountMinor);
        Assert.Equal("840", status.Currency);
        Assert.Equal("Finished", status.RawStatus);
    }

    /// <summary>A partially paid payment is never paid and carries no transaction id.</summary>
    [Fact]
    public void Map_PartiallyPaid_IsNeverPaid()
    {
        var status = NowPaymentsPaymentStatusMapper.Map(Make(NowPaymentsPaymentStatus.PartiallyPaid));

        Assert.NotEqual(GatewayPaymentState.Paid, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
    }

    /// <summary>A finished payment whose amount or currency cannot be read stays pending instead of being paid on trust.</summary>
    [Fact]
    public void Map_FinishedWithoutReadableAmount_StaysPending()
    {
        Assert.Equal(GatewayPaymentState.Pending, NowPaymentsPaymentStatusMapper.Map(Make(NowPaymentsPaymentStatus.Finished, null)).State);
        Assert.Equal(GatewayPaymentState.Pending, NowPaymentsPaymentStatusMapper.Map(Make(NowPaymentsPaymentStatus.Finished, 10m, "BTC")).State);
        Assert.Equal(GatewayPaymentState.Pending, NowPaymentsPaymentStatusMapper.Map(Make(NowPaymentsPaymentStatus.Finished, 10m, null)).State);
    }
}
