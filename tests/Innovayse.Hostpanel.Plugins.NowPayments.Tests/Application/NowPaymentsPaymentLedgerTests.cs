using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.NowPayments.Application;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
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

        Assert.True(await ledger.RecordAsync(Make("confirming", 5), CancellationToken.None));
        Assert.False(await ledger.RecordAsync(Make("confirming", 5), CancellationToken.None));
        Assert.False(await ledger.RecordAsync(Make("waiting"), CancellationToken.None));
        Assert.Equal(1, _store.Writes);
    }

    /// <summary>
    /// A store with the conditional write takes the first report of an order with it, keeps an open payment without
    /// an expiry and a settled one without an expiry either, and the answers stay the same.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RecordAsync_StoreWithConditionalWrite_UsesItAndKeepsEveryPaymentWithoutAnExpiry()
    {
        var store = new FakeAdvancedPluginStore();
        var ledger = new NowPaymentsPaymentLedger(store);

        Assert.True(await ledger.RecordAsync(Make("confirming", 1), CancellationToken.None));
        Assert.False(await ledger.RecordAsync(Make("confirming", 1), CancellationToken.None));
        Assert.False(await ledger.RecordAsync(Make("waiting"), CancellationToken.None));
        Assert.Empty(store.TimesToLive);

        Assert.True(await ledger.RecordAsync(Make("finished", 2), CancellationToken.None));

        Assert.Empty(store.TimesToLive);
        Assert.Equal("finished", (await ledger.FindAsync("INV-1", CancellationToken.None))!.RawStatus);
        Assert.Equal(4, store.ConditionalWrites);
    }

    /// <summary>
    /// A settled payment is still kept after the longest time the host's store keeps a value, so a replayed or late
    /// report of it, settled or older, is answered from it: nothing is written and the settled payment stays, instead
    /// of the report being taken for the first of the order.
    /// </summary>
    /// <param name="word">The status word of the report that comes late.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("finished")]
    [InlineData("confirming")]
    public async Task RecordAsync_ALateReportOfASettledPayment_IsAnsweredFromTheKeptPayment(string word)
    {
        var store = new FakeAdvancedPluginStore();
        var ledger = new NowPaymentsPaymentLedger(store);
        await ledger.RecordAsync(Make("finished", 2), CancellationToken.None);

        store.Elapse(PluginStoreLimits.MaxTimeToLive + TimeSpan.FromDays(1));
        var written = await ledger.RecordAsync(Make(word, word == "finished" ? 2 : 1), CancellationToken.None);

        Assert.False(written);
        Assert.Equal(1, store.Writes);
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

        Assert.Single(results, recorded => recorded);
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
