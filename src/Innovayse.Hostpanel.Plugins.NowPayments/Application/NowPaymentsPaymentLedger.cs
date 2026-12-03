using System.Globalization;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Application;

/// <summary>
/// The payments this plugin knows about, kept in the host's plugin store under the order number. A verified
/// notification writes here and the host's status poll reads here, because the SDK gives a callback no other way to
/// reach a poll. A payment is kept as one line of text: the fields joined by semicolons, the amount with a dot, the
/// time in round-trip form and a flag that tells a refund of a finished payment.
/// </summary>
internal sealed class NowPaymentsPaymentLedger
{
    /// <summary>
    /// The prefix of the store key under which a payment is kept.
    /// </summary>
    private const string KeyPrefix = "nowpayments:payment:";

    /// <summary>
    /// The separator between the fields of the stored text; no field can contain it.
    /// </summary>
    private const char FieldSeparator = ';';

    /// <summary>
    /// The number of fields in the stored text.
    /// </summary>
    private const int FieldCount = 7;

    /// <summary>
    /// The number of fields entries written before the finished flag existed hold; they are read as not finished.
    /// </summary>
    private const int LegacyFieldCount = 6;

    /// <summary>
    /// The stored text of a true flag.
    /// </summary>
    private const string FlagSet = "1";

    /// <summary>
    /// The stored text of a false flag.
    /// </summary>
    private const string FlagClear = "0";

    /// <summary>
    /// The round-trip date and time format the update time is stored in.
    /// </summary>
    private const string RoundTripFormat = "O";

    /// <summary>
    /// How long a payment is kept: the longest time to live the host's store allows. A key that expires frees its
    /// place in the key quota, so the number of kept payments is bounded by the orders of one retention period instead
    /// of growing with the whole history.
    /// </summary>
    private static readonly TimeSpan Retention = PluginStoreLimits.MaxTimeToLive;

    /// <summary>
    /// The plugin-wide store the host provides.
    /// </summary>
    private readonly IPluginStore _store;

    /// <summary>
    /// Initializes the ledger.
    /// </summary>
    /// <param name="store">The plugin-wide store the host provides.</param>
    public NowPaymentsPaymentLedger(IPluginStore store)
    {
        _store = store;
    }

    /// <summary>
    /// Finds the payment kept for an order.
    /// </summary>
    /// <param name="orderId">The order number; must satisfy <see cref="NowPaymentsOrderIds.IsValid"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The payment, or <see langword="null"/> when none was reported yet or the kept text is unreadable.
    /// </returns>
    public async Task<NowPaymentsPayment?> FindAsync(string orderId, CancellationToken ct)
    {
        return FromStoredText(await _store.GetAsync(KeyPrefix + orderId, ct));
    }

    /// <summary>
    /// Keeps a payment when it is newer than the one already kept. The first report of an order is written with one
    /// conditional write when the host's store supports it (<see cref="IPluginStoreAdvanced"/>), so two simultaneous
    /// first reports cannot both be written. Replacing a kept report is a read and a write on any store, so two
    /// simultaneous later reports may both pass the check; the later write is the one NOWPayments sent last in
    /// practice, and a poll corrects the rest. A payment is written with <see cref="Retention"/> as its time to live
    /// when the store supports one, a settled one included. After that time the order reads as not reported, so a
    /// replayed report of it is kept as a first one; the host has settled the order long before that.
    /// </summary>
    /// <param name="payment">
    /// The payment to keep. It must come from a verified notification or a lookup, where every text field is already
    /// checked (<see cref="NowPaymentsOrderIds.IsValid"/> for the order number, digits for the payment id,
    /// <see cref="NowPaymentsPayment.IsStatusWord"/> for the status and <see cref="NowPaymentsCurrencies.IsCode"/> for
    /// the currency), so no field can hold the separator.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see cref="NowPaymentsRecordOutcome.Written"/> when the payment was written,
    /// <see cref="NowPaymentsRecordOutcome.Unchanged"/> when a newer or equal report is kept, and
    /// <see cref="NowPaymentsRecordOutcome.StoreFull"/> when the store refused a new key because it is full.
    /// </returns>
    public async Task<NowPaymentsRecordOutcome> RecordAsync(NowPaymentsPayment payment, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(payment);
        var key = KeyPrefix + payment.OrderId;
        var text = ToStoredText(payment);
        try
        {
            if (await TryClaimAsync(key, text, ct))
            {
                return NowPaymentsRecordOutcome.Written;
            }

            var kept = await FindAsync(payment.OrderId, ct);
            if (!payment.Supersedes(kept))
            {
                return NowPaymentsRecordOutcome.Unchanged;
            }

            // Compared after the history is carried, so a repeat of a refund report is still a repeat.
            var carried = payment.CarryHistory(kept);
            if (carried == kept)
            {
                return NowPaymentsRecordOutcome.Unchanged;
            }

            await WriteAsync(key, ToStoredText(carried), ct);
            return NowPaymentsRecordOutcome.Written;
        }
        catch (PluginStoreQuotaException)
        {
            // The store is full: the caller decides what that means for its answer.
            return NowPaymentsRecordOutcome.StoreFull;
        }
    }

    /// <summary>
    /// Writes a value only when the key is absent: one atomic conditional write when the store supports it, and a read
    /// followed by a write when it does not.
    /// </summary>
    /// <param name="key">The store key.</param>
    /// <param name="text">The stored text.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see langword="true"/> when this call wrote the value; <see langword="false"/> when the key existed.
    /// </returns>
    /// <exception cref="PluginStoreQuotaException">The key is new and the store is full.</exception>
    private async Task<bool> TryClaimAsync(string key, string text, CancellationToken ct)
    {
        if (_store is IPluginStoreAdvanced advanced)
        {
            return await advanced.SetIfAbsentAsync(key, text, Retention, ct);
        }

        if (await _store.GetAsync(key, ct) is not null)
        {
            return false;
        }

        await _store.SetAsync(key, text, ct);
        return true;
    }

    /// <summary>
    /// Replaces the value of a key, with <see cref="Retention"/> as its time to live when the store supports one.
    /// </summary>
    /// <param name="key">The store key.</param>
    /// <param name="text">The stored text.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the value is saved.</returns>
    /// <exception cref="PluginStoreQuotaException">The key expired meanwhile, is new again and the store is full.</exception>
    private Task WriteAsync(string key, string text, CancellationToken ct)
    {
        return _store is IPluginStoreAdvanced advanced
            ? advanced.SetAsync(key, text, Retention, ct)
            : _store.SetAsync(key, text, ct);
    }

    /// <summary>
    /// Writes a payment as the text kept in the plugin store.
    /// </summary>
    /// <param name="payment">The payment.</param>
    /// <returns>The text.</returns>
    private static string ToStoredText(NowPaymentsPayment payment)
    {
        return string.Join(
            FieldSeparator,
            payment.OrderId,
            payment.PaymentId,
            payment.RawStatus,
            payment.PriceAmount?.ToString(CultureInfo.InvariantCulture),
            payment.PriceCurrency,
            payment.UpdatedAt.ToString(RoundTripFormat, CultureInfo.InvariantCulture),
            payment.WasFinished ? FlagSet : FlagClear);
    }

    /// <summary>
    /// Reads a payment back from the text <see cref="ToStoredText"/> wrote.
    /// </summary>
    /// <param name="text">The stored text; may be <see langword="null"/>.</param>
    /// <returns>The payment, or <see langword="null"/> when the text is missing or not in the stored form.</returns>
    private static NowPaymentsPayment? FromStoredText(string? text)
    {
        var fields = text?.Split(FieldSeparator);
        if (fields is null
            || fields.Length is not (LegacyFieldCount or FieldCount)
            || !NowPaymentsPayment.IsStatusWord(fields[2]))
        {
            return null;
        }

        var wasFinished = fields.Length == FieldCount && fields[6] == FlagSet;
        if (fields.Length == FieldCount && !wasFinished && fields[6] != FlagClear)
        {
            return null;
        }

        decimal? amount = null;
        if (fields[3].Length > 0)
        {
            if (!decimal.TryParse(fields[3], NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
            {
                return null;
            }

            amount = parsed;
        }

        var styles = DateTimeStyles.AssumeUniversal;
        if (!DateTimeOffset.TryParse(fields[5], CultureInfo.InvariantCulture, styles, out var updatedAt))
        {
            return null;
        }

        var currency = fields[4].Length == 0 ? null : fields[4];
        return new NowPaymentsPayment(fields[0], fields[1], fields[2], amount, currency, updatedAt, wasFinished);
    }
}
