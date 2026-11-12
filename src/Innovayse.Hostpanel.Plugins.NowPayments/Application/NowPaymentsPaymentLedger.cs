using System.Globalization;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Application;

/// <summary>
/// The payments this plugin knows about, kept in the host's plugin store under the order number. A verified
/// notification writes here and the host's status poll reads here, because the SDK gives a callback no other way to
/// reach a poll. A payment is kept as one line of text: the fields joined by semicolons, the amount with a dot and the
/// time in round-trip form.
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
    private const int FieldCount = 6;

    /// <summary>
    /// The round-trip date and time format the update time is stored in.
    /// </summary>
    private const string RoundTripFormat = "O";

    /// <summary>
    /// How long a payment that NOWPayments will not change any more is kept: the longest the store allows. A payment
    /// that may still move is kept until a later report replaces it.
    /// </summary>
    private static readonly TimeSpan SettledTimeToLive = TimeSpan.FromDays(30);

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
    /// practice, and a poll corrects the rest. A settled payment is kept for 30 days when the store can expire values.
    /// </summary>
    /// <param name="payment">
    /// The payment to keep. It must come from a verified notification or a lookup, where every text field is already
    /// checked (<see cref="NowPaymentsOrderIds.IsValid"/> for the order number, digits for the payment id,
    /// <see cref="NowPaymentsPayment.IsStatusWord"/> for the status and <see cref="NowPaymentsCurrencies.IsCode"/> for
    /// the currency), so no field can hold the separator.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see langword="true"/> when the payment was written, <see langword="false"/> when a newer or equal report is
    /// kept.
    /// </returns>
    public async Task<bool> RecordAsync(NowPaymentsPayment payment, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(payment);
        var key = KeyPrefix + payment.OrderId;
        var text = ToStoredText(payment);
        var timeToLive = payment.IsFinal ? SettledTimeToLive : (TimeSpan?)null;
        if (await TryClaimAsync(key, text, timeToLive, ct))
        {
            return true;
        }

        var kept = await FindAsync(payment.OrderId, ct);
        if (!payment.Supersedes(kept) || payment == kept)
        {
            return false;
        }

        await WriteAsync(key, text, timeToLive, ct);
        return true;
    }

    /// <summary>
    /// Writes a value only when the key is absent: one atomic conditional write when the store supports it, and a read
    /// followed by a write when it does not.
    /// </summary>
    /// <param name="key">The store key.</param>
    /// <param name="text">The stored text.</param>
    /// <param name="timeToLive">How long the value lives, or <see langword="null"/> until it is replaced.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see langword="true"/> when this call wrote the value; <see langword="false"/> when the key existed.
    /// </returns>
    private async Task<bool> TryClaimAsync(string key, string text, TimeSpan? timeToLive, CancellationToken ct)
    {
        if (_store is IPluginStoreAdvanced advanced)
        {
            return await advanced.SetIfAbsentAsync(key, text, timeToLive, ct);
        }

        if (await _store.GetAsync(key, ct) is not null)
        {
            return false;
        }

        await _store.SetAsync(key, text, ct);
        return true;
    }

    /// <summary>
    /// Replaces the value of a key, with a time to live when the store supports one.
    /// </summary>
    /// <param name="key">The store key.</param>
    /// <param name="text">The stored text.</param>
    /// <param name="timeToLive">How long the value lives, or <see langword="null"/> until it is replaced.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the value is written.</returns>
    private Task WriteAsync(string key, string text, TimeSpan? timeToLive, CancellationToken ct)
    {
        return _store is IPluginStoreAdvanced advanced && timeToLive is { } lifetime
            ? advanced.SetAsync(key, text, lifetime, ct)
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
            payment.UpdatedAt.ToString(RoundTripFormat, CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Reads a payment back from the text <see cref="ToStoredText"/> wrote.
    /// </summary>
    /// <param name="text">The stored text; may be <see langword="null"/>.</param>
    /// <returns>The payment, or <see langword="null"/> when the text is missing or not in the stored form.</returns>
    private static NowPaymentsPayment? FromStoredText(string? text)
    {
        var fields = text?.Split(FieldSeparator);
        if (fields is null || fields.Length != FieldCount || !NowPaymentsPayment.IsStatusWord(fields[2]))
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
        return new NowPaymentsPayment(fields[0], fields[1], fields[2], amount, currency, updatedAt);
    }
}
