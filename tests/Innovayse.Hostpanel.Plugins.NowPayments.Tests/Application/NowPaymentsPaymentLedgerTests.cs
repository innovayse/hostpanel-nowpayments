using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.NowPayments.Application;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Application;

/// <summary>
/// The ledger that keeps the reported payments in the plugin store: what it writes, reads back and refuses to read.
/// </summary>
public sealed class NowPaymentsPaymentLedgerTests
{
    /// <summary>
    /// The key the sample order is kept under.
    /// </summary>
    private const string StoredKey = "nowpayments:payment:INV-1";

    /// <summary>
    /// A fixed starting moment.
    /// </summary>
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The store the ledger keeps payments in.
    /// </summary>
    private readonly FakePluginStore _store = new();

    /// <summary>
    /// A payment survives the trip through the store, with and without an amount, and keeps NOWPayments' own word.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RecordAsync_ThenFindAsync_RoundTrips()
    {
        var ledger = new NowPaymentsPaymentLedger(_store);
        var full = Make("partially_paid", 3);
        var bare = new NowPaymentsPayment("INV-2", "7", "settled", null, null, T0);

        await ledger.RecordAsync(full, CancellationToken.None);
        await ledger.RecordAsync(bare, CancellationToken.None);

        Assert.Equal(full, await ledger.FindAsync("INV-1", CancellationToken.None));
        var readBack = await ledger.FindAsync("INV-2", CancellationToken.None);
        Assert.Equal(bare, readBack);
        Assert.Equal("settled", readBack!.RawStatus);
    }

    /// <summary>
    /// The same report twice is written once, and an older report never replaces a newer one.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RecordAsync_RepeatedAndOlderReports_AreNotWritten()
    {
        var ledger = new NowPaymentsPaymentLedger(_store);

        Assert.Equal(NowPaymentsRecordOutcome.Written, await ledger.RecordAsync(Make("confirming", 5), CancellationToken.None));
        Assert.Equal(NowPaymentsRecordOutcome.Unchanged, await ledger.RecordAsync(Make("confirming", 5), CancellationToken.None));
        Assert.Equal(NowPaymentsRecordOutcome.Unchanged, await ledger.RecordAsync(Make("waiting"), CancellationToken.None));
        Assert.Equal(1, _store.Writes);
    }

    /// <summary>
    /// A store with the conditional write takes the first report of an order with it, and every payment written, open
    /// or settled, first or replacing, expires after the longest time the host's store keeps a value, so the keys of
    /// finished orders free their place in the key quota.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RecordAsync_StoreWithConditionalWrite_UsesItAndGivesEveryPaymentATimeToLive()
    {
        var store = new FakeAdvancedPluginStore();
        var ledger = new NowPaymentsPaymentLedger(store);

        Assert.Equal(NowPaymentsRecordOutcome.Written, await ledger.RecordAsync(Make("confirming", 1), CancellationToken.None));
        Assert.Equal(PluginStoreLimits.MaxTimeToLive, store.TimesToLive[StoredKey]);
        Assert.Equal(NowPaymentsRecordOutcome.Unchanged, await ledger.RecordAsync(Make("confirming", 1), CancellationToken.None));
        Assert.Equal(NowPaymentsRecordOutcome.Unchanged, await ledger.RecordAsync(Make("waiting"), CancellationToken.None));

        Assert.Equal(NowPaymentsRecordOutcome.Written, await ledger.RecordAsync(Make("finished", 2), CancellationToken.None));

        Assert.Equal(PluginStoreLimits.MaxTimeToLive, store.TimesToLive[StoredKey]);
        Assert.Equal("finished", (await ledger.FindAsync("INV-1", CancellationToken.None))!.RawStatus);
        Assert.Equal(4, store.ConditionalWrites);
    }

    /// <summary>
    /// After the retention time a payment is gone from the store, so its place in the key quota is free again, and a
    /// late report of the order is kept as the first one.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RecordAsync_AfterTheRetentionTime_TheKeyIsFreeAgain()
    {
        var store = new FakeAdvancedPluginStore { KeyLimit = 1 };
        var ledger = new NowPaymentsPaymentLedger(store);
        await ledger.RecordAsync(Make("finished", 2), CancellationToken.None);
        var other = new NowPaymentsPayment("INV-2", "43", "waiting", 5m, "USD", T0);
        Assert.Equal(NowPaymentsRecordOutcome.StoreFull, await ledger.RecordAsync(other, CancellationToken.None));

        store.Elapse(PluginStoreLimits.MaxTimeToLive);

        Assert.Null(await ledger.FindAsync("INV-1", CancellationToken.None));
        Assert.Equal(NowPaymentsRecordOutcome.Written, await ledger.RecordAsync(other, CancellationToken.None));
        Assert.Equal(other, await ledger.FindAsync("INV-2", CancellationToken.None));
    }

    /// <summary>
    /// A store that holds the most keys it may refuses the first report of a new order: the ledger answers that the
    /// store is full instead of throwing, and writes nothing.
    /// </summary>
    /// <param name="advanced">Whether the store has the optional capabilities of the host's store.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecordAsync_StoreAtItsKeyLimit_ReportsStoreFullAndWritesNothing(bool advanced)
    {
        FakePluginStore store = advanced ? new FakeAdvancedPluginStore() : new FakePluginStore();
        var ledger = new NowPaymentsPaymentLedger(store);
        await ledger.RecordAsync(Make("waiting"), CancellationToken.None);
        store.KeyLimit = store.Values.Count;
        var writes = store.Writes;
        var other = new NowPaymentsPayment("INV-2", "43", "waiting", 5m, "USD", T0);

        var outcome = await ledger.RecordAsync(other, CancellationToken.None);

        Assert.Equal(NowPaymentsRecordOutcome.StoreFull, outcome);
        Assert.Equal(writes, store.Writes);
        Assert.Null(await ledger.FindAsync("INV-2", CancellationToken.None));
    }

    /// <summary>
    /// A full store still takes the newer report of an order it already keeps, because replacing a value never needs a
    /// new key.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RecordAsync_StoreAtItsKeyLimit_StillReplacesAKeptPayment()
    {
        var store = new FakeAdvancedPluginStore();
        var ledger = new NowPaymentsPaymentLedger(store);
        await ledger.RecordAsync(Make("waiting"), CancellationToken.None);
        store.KeyLimit = store.Values.Count;

        var outcome = await ledger.RecordAsync(Make("finished", 2), CancellationToken.None);

        Assert.Equal(NowPaymentsRecordOutcome.Written, outcome);
        Assert.Equal("finished", (await ledger.FindAsync("INV-1", CancellationToken.None))!.RawStatus);
    }

    /// <summary>
    /// Two first reports of one order at the same time: exactly one of them is the first.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RecordAsync_TwoSimultaneousFirstReports_WriteOnce()
    {
        var store = new FakeAdvancedPluginStore();

        var results = await Task.WhenAll(
            new NowPaymentsPaymentLedger(store).RecordAsync(Make("waiting"), CancellationToken.None),
            new NowPaymentsPaymentLedger(store).RecordAsync(Make("waiting"), CancellationToken.None));

        Assert.Single(results, outcome => outcome == NowPaymentsRecordOutcome.Written);
        Assert.Equal(1, store.Writes);
    }

    /// <summary>
    /// An order nothing was reported for is found as nothing.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindAsync_UnknownOrder_IsNull()
    {
        var found = await new NowPaymentsPaymentLedger(_store).FindAsync("INV-9", CancellationToken.None);

        Assert.Null(found);
    }

    /// <summary>
    /// Text in the store that is not in the stored form reads as nothing.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData("a;b;c")]
    [InlineData("INV-1;1;Waiting;1;USD;2026-01-01T12:00:00.0000000+00:00")]
    [InlineData("INV-1;1;waiting;notanumber;USD;2026-01-01T12:00:00.0000000+00:00")]
    [InlineData("INV-1;1;waiting;1;USD;notatime")]
    public async Task FindAsync_Garbage_IsNull(string text)
    {
        await _store.SetAsync(StoredKey, text, CancellationToken.None);

        var found = await new NowPaymentsPaymentLedger(_store).FindAsync("INV-1", CancellationToken.None);

        Assert.Null(found);
    }

    /// <summary>
    /// Builds a payment of the sample order.
    /// </summary>
    /// <param name="word">The status word.</param>
    /// <param name="minutes">Minutes after the starting moment.</param>
    /// <returns>The payment.</returns>
    private static NowPaymentsPayment Make(string word, int minutes = 0)
    {
        return new NowPaymentsPayment("INV-1", "42", word, 10.5m, "USD", T0.AddMinutes(minutes));
    }
}
