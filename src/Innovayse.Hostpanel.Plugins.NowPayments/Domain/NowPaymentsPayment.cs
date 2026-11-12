using System.Diagnostics.CodeAnalysis;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain;

/// <summary>
/// A payment as the plugin understands it, free of any wire format: what a verified notification or a payment lookup
/// says about the payment made for one order.
/// </summary>
/// <param name="OrderId">The order number the invoice was created with; the gateway order id of this plugin.</param>
/// <param name="PaymentId">The NOWPayments payment id, digits only.</param>
/// <param name="RawStatus">The status word exactly as NOWPayments wrote it; see <see cref="IsStatusWord"/>.</param>
/// <param name="PriceAmount">
/// The invoiced amount in <paramref name="PriceCurrency"/>, or <see langword="null"/> when NOWPayments gave none.
/// </param>
/// <param name="PriceCurrency">
/// The alphabetic code of the invoiced currency, or <see langword="null"/> when NOWPayments gave none.
/// </param>
/// <param name="UpdatedAt">When NOWPayments last changed the payment; orders two reports of the same order.</param>
internal sealed record NowPaymentsPayment(
    string OrderId,
    string PaymentId,
    string RawStatus,
    decimal? PriceAmount,
    string? PriceCurrency,
    DateTimeOffset UpdatedAt)
{
    /// <summary>
    /// The longest status word accepted.
    /// </summary>
    private const int MaxStatusWordLength = 32;

    /// <summary>
    /// Gets the status the word stands for; <see cref="NowPaymentsPaymentStatus.Unknown"/> for a word the plugin does
    /// not know.
    /// </summary>
    public NowPaymentsPaymentStatus Status => NowPaymentsStatusWords.ParseStatus(RawStatus);

    /// <summary>
    /// Gets a value indicating whether NOWPayments will not change the payment any more on its own: finished, failed,
    /// refunded or expired. A payment that is not final may still move, so it is worth asking NOWPayments about it.
    /// </summary>
    public bool IsFinal => Status is NowPaymentsPaymentStatus.Finished
        or NowPaymentsPaymentStatus.Failed
        or NowPaymentsPaymentStatus.Refunded
        or NowPaymentsPaymentStatus.Expired;

    /// <summary>
    /// Tells whether a text can be kept as a status word: 1 to 32 lower-case letters and underscores. Anything else is
    /// not a status word NOWPayments writes, and could not be kept in the stored text.
    /// </summary>
    /// <param name="word">The text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the text is usable as <see cref="RawStatus"/>.</returns>
    public static bool IsStatusWord([NotNullWhen(true)] string? word)
    {
        return word is { Length: > 0 and <= MaxStatusWordLength } && word.All(c => c is (>= 'a' and <= 'z') or '_');
    }

    /// <summary>
    /// Tells whether this report should replace the one already kept for the order. The newer report wins, so a late
    /// notification never undoes a later one. A finished payment is the exception: only a newer refund replaces it, so
    /// no stray report can turn a settled payment back into an open one.
    /// </summary>
    /// <param name="kept">The report kept so far, or <see langword="null"/> when there is none.</param>
    /// <returns><see langword="true"/> when this report must be kept instead.</returns>
    public bool Supersedes(NowPaymentsPayment? kept)
    {
        if (kept is null)
        {
            return true;
        }

        if (UpdatedAt < kept.UpdatedAt)
        {
            return false;
        }

        return kept.Status != NowPaymentsPaymentStatus.Finished || Status == NowPaymentsPaymentStatus.Refunded;
    }
}
