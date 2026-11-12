using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Application;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Application;

/// <summary>
/// How each NOWPayments status maps to the SDK's payment state: only a finished payment is ever paid.
/// </summary>
public sealed class NowPaymentsPaymentStatusMapperTests
{
    /// <summary>
    /// The word and the state each status maps to; a status without an entry fails the test.
    /// </summary>
    private static readonly Dictionary<NowPaymentsPaymentStatus, (string Word, GatewayPaymentState State)> Expected =
        new()
        {
            [NowPaymentsPaymentStatus.Unknown] = ("settled", GatewayPaymentState.Pending),
            [NowPaymentsPaymentStatus.Waiting] = ("waiting", GatewayPaymentState.Pending),
            [NowPaymentsPaymentStatus.Confirming] = ("confirming", GatewayPaymentState.Pending),
            [NowPaymentsPaymentStatus.Confirmed] = ("confirmed", GatewayPaymentState.Pending),
            [NowPaymentsPaymentStatus.Sending] = ("sending", GatewayPaymentState.Pending),
            [NowPaymentsPaymentStatus.PartiallyPaid] = ("partially_paid", GatewayPaymentState.Pending),
            [NowPaymentsPaymentStatus.Finished] = ("finished", GatewayPaymentState.Paid),
            [NowPaymentsPaymentStatus.Failed] = ("failed", GatewayPaymentState.Declined),
            [NowPaymentsPaymentStatus.Refunded] = ("refunded", GatewayPaymentState.Declined),
            [NowPaymentsPaymentStatus.Expired] = ("expired", GatewayPaymentState.Declined),
        };

    /// <summary>
    /// Every status maps to the state the SDK defines for it, reports the name of the status that was read as the raw
    /// status, and has an expectation here.
    /// </summary>
    [Fact]
    public void Map_EveryStatus_GivesTheDefinedStateAndTheStatusName()
    {
        foreach (var status in Enum.GetValues<NowPaymentsPaymentStatus>())
        {
            Assert.True(Expected.ContainsKey(status), $"The status {status} has no expectation.");
            var expected = Expected[status];

            var mapped = NowPaymentsPaymentStatusMapper.Map(Make(expected.Word));

            Assert.Equal(expected.State, mapped.State);
            Assert.Equal(status.ToString(), mapped.RawStatus);
        }
    }

    /// <summary>
    /// A word the plugin does not know never reaches the raw status: it shows as the unknown status.
    /// </summary>
    [Fact]
    public void Map_UnknownWord_ShowsTheUnknownStatusNotTheWord()
    {
        var status = NowPaymentsPaymentStatusMapper.Map(Make("free_text_from_server"));

        Assert.Equal("Unknown", status.RawStatus);
    }

    /// <summary>
    /// A finished payment reports the payment id, the invoiced amount in minor units and the numeric currency.
    /// </summary>
    [Fact]
    public void Map_Finished_ReportsTransactionAmountAndCurrency()
    {
        var status = NowPaymentsPaymentStatusMapper.Map(Make("finished"));

        Assert.Equal("42", status.TransactionId);
        Assert.Equal(1050L, status.AmountMinor);
        Assert.Equal("840", status.Currency);
    }

    /// <summary>
    /// A partially paid payment is never paid and carries no transaction id.
    /// </summary>
    [Fact]
    public void Map_PartiallyPaid_IsNeverPaid()
    {
        var status = NowPaymentsPaymentStatusMapper.Map(Make("partially_paid"));

        Assert.NotEqual(GatewayPaymentState.Paid, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
    }

    /// <summary>
    /// A finished payment whose amount or currency cannot be read, or whose amount is not a whole number of minor
    /// units, stays pending instead of being paid on trust or rounded.
    /// </summary>
    [Fact]
    public void Map_FinishedWithoutReadableAmount_StaysPending()
    {
        Assert.Equal(GatewayPaymentState.Pending, StateOf(Make("finished", null)));
        Assert.Equal(GatewayPaymentState.Pending, StateOf(Make("finished", 10m, "BTC")));
        Assert.Equal(GatewayPaymentState.Pending, StateOf(Make("finished", 10m, null)));
        Assert.Equal(GatewayPaymentState.Pending, StateOf(Make("finished", 10.505m)));
        Assert.Equal(GatewayPaymentState.Pending, StateOf(Make("finished", 10.5m, "JPY")));
    }

    /// <summary>
    /// Builds a payment of the sample order.
    /// </summary>
    /// <param name="word">The status word.</param>
    /// <param name="amount">The invoiced amount.</param>
    /// <param name="currency">The invoiced currency.</param>
    /// <returns>The payment.</returns>
    private static NowPaymentsPayment Make(string word, decimal? amount = 10.5m, string? currency = "USD")
    {
        return new NowPaymentsPayment("INV-1", "42", word, amount, currency, DateTimeOffset.UnixEpoch);
    }

    /// <summary>
    /// Maps a payment and reports the state only.
    /// </summary>
    /// <param name="payment">The payment.</param>
    /// <returns>The state it maps to.</returns>
    private static GatewayPaymentState StateOf(NowPaymentsPayment payment)
    {
        return NowPaymentsPaymentStatusMapper.Map(payment).State;
    }
}
