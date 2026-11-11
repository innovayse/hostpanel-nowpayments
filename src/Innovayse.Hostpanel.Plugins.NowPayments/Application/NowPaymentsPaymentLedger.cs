using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Application;

/// <summary>
/// The payments this plugin knows about, kept in the host's plugin store under the order number. A verified notification
/// writes here and the host's status poll reads here, because the SDK gives a callback no other way to reach a poll.
/// </summary>
internal sealed class NowPaymentsPaymentLedger
{
    /// <summary>The prefix of the store key under which a payment is kept.</summary>
    private const string KeyPrefix = "nowpayments:payment:";

    /// <summary>The plugin-wide store the host provides.</summary>
    private readonly IPluginStore _store;

    /// <summary>Initializes the ledger.</summary>
    /// <param name="store">The plugin-wide store the host provides.</param>
    public NowPaymentsPaymentLedger(IPluginStore store)
    {
        _store = store;
    }

    /// <summary>Finds the payment kept for an order.</summary>
    /// <param name="orderId">The order number; must satisfy <see cref="NowPaymentsOrderIds.IsValid"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The payment, or <see langword="null"/> when none was reported yet or the kept text is unreadable.</returns>
    public async Task<NowPaymentsPayment?> FindAsync(string orderId, CancellationToken ct)
    {
        return NowPaymentsPayment.FromStoredText(await _store.GetAsync(KeyPrefix + orderId, ct));
    }

    /// <summary>
    /// Keeps a payment when it is newer than the one already kept. The store has no compare and set, so two simultaneous
    /// reports may both pass the check; the later write is the one NOWPayments sent last in practice, and a poll corrects the
    /// rest.
    /// </summary>
    /// <param name="payment">The payment to keep; its order number must satisfy <see cref="NowPaymentsOrderIds.IsValid"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the payment was written, <see langword="false"/> when a newer or equal report is kept.</returns>
    public async Task<bool> RecordAsync(NowPaymentsPayment payment, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(payment);
        var kept = await FindAsync(payment.OrderId, ct);
        if (!payment.Supersedes(kept) || payment == kept)
        {
            return false;
        }

        await _store.SetAsync(KeyPrefix + payment.OrderId, payment.ToStoredText(), ct);
        return true;
    }
}
