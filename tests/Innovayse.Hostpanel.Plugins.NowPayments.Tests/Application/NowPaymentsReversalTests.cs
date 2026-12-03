using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Application;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Application;

/// <summary>
/// A payment that was paid and then refunded is reported as reversed; one that never finished is only declined.
/// </summary>
public sealed class NowPaymentsReversalTests
{
    /// <summary>
    /// A fixed starting moment.
    /// </summary>
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// A refund that follows a finished payment is answered as reversed, with no transaction id.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RefundAfterFinished_IsReversed()
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("finished"));
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("refunded", NowPaymentsSamples.LaterTime));

        var status = await harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Reversed, status.State);
        Assert.Null(status.TransactionId);
        Assert.Equal("Refunded", status.RawStatus);
    }

    /// <summary>
    /// A refund of a payment that never finished took back nothing the host recorded, so it is only declined.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RefundWithoutFinished_IsDeclined()
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("partially_paid"));
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("refunded", NowPaymentsSamples.LaterTime));

        var status = await harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
    }

    /// <summary>
    /// A repeat of the refund report is a repeat, not a second write, so it does not ask the host to read the order
    /// again.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RecordAsync_RepeatedRefundAfterFinished_IsUnchanged()
    {
        var ledger = new NowPaymentsPaymentLedger(new FakePluginStore());
        await ledger.RecordAsync(Make("finished", 0), CancellationToken.None);
        var refund = Make("refunded", 5);

        Assert.Equal(NowPaymentsRecordOutcome.Written, await ledger.RecordAsync(refund, CancellationToken.None));
        Assert.Equal(NowPaymentsRecordOutcome.Unchanged, await ledger.RecordAsync(refund, CancellationToken.None));
        Assert.True((await ledger.FindAsync("INV-1", CancellationToken.None))!.IsReversal);
    }

    /// <summary>
    /// An entry written before the flag existed has six fields and reads as not finished before; an entry with an
    /// unreadable flag is not read.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindAsync_LegacyAndBrokenEntries_AreReadOrRefused()
    {
        var store = new FakePluginStore();
        var ledger = new NowPaymentsPaymentLedger(store);
        await store.SetAsync("nowpayments:payment:INV-1", "INV-1;7;refunded;;;2026-01-01T12:00:00.0000000+00:00", CancellationToken.None);
        await store.SetAsync("nowpayments:payment:INV-2", "INV-2;7;refunded;;;2026-01-01T12:00:00.0000000+00:00;x", CancellationToken.None);

        var legacy = await ledger.FindAsync("INV-1", CancellationToken.None);

        Assert.NotNull(legacy);
        Assert.False(legacy!.IsReversal);
        Assert.Null(await ledger.FindAsync("INV-2", CancellationToken.None));
    }

    /// <summary>
    /// A failed payment is declined with a processing error as the reason; an expired one gives no reason.
    /// </summary>
    [Fact]
    public void Map_FailedAndExpired_ReasonOnlyForFailed()
    {
        Assert.Equal(
            PaymentFailureReason.ProcessingError,
            NowPaymentsPaymentStatusMapper.Map(Make("failed", 0)).FailureReason);
        Assert.Null(NowPaymentsPaymentStatusMapper.Map(Make("expired", 0)).FailureReason);
    }

    /// <summary>
    /// Builds a payment of the sample order.
    /// </summary>
    /// <param name="word">The status word.</param>
    /// <param name="minutes">Minutes after the starting moment of the report.</param>
    /// <returns>The payment.</returns>
    private static NowPaymentsPayment Make(string word, int minutes)
    {
        return new NowPaymentsPayment("INV-1", "42", word, 10.5m, "USD", T0.AddMinutes(minutes));
    }
}
