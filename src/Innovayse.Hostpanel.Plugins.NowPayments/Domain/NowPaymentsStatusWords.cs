using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain;

/// <summary>
/// Reads NOWPayments' status words into the plugin's status enum.
/// </summary>
internal static class NowPaymentsStatusWords
{
    /// <summary>
    /// Reads a status word. Only the nine words NOWPayments documents, spelled exactly in lower case, are understood;
    /// any other word, including a different spelling or case and an empty or missing one, is
    /// <see cref="NowPaymentsPaymentStatus.Unknown"/>, so a status added later never counts as success.
    /// </summary>
    /// <param name="raw">The status word as NOWPayments sent it; may be <see langword="null"/>.</param>
    /// <returns>The status.</returns>
    public static NowPaymentsPaymentStatus ParseStatus(string? raw)
    {
        return raw switch
        {
            "waiting" => NowPaymentsPaymentStatus.Waiting,
            "confirming" => NowPaymentsPaymentStatus.Confirming,
            "confirmed" => NowPaymentsPaymentStatus.Confirmed,
            "sending" => NowPaymentsPaymentStatus.Sending,
            "partially_paid" => NowPaymentsPaymentStatus.PartiallyPaid,
            "finished" => NowPaymentsPaymentStatus.Finished,
            "failed" => NowPaymentsPaymentStatus.Failed,
            "refunded" => NowPaymentsPaymentStatus.Refunded,
            "expired" => NowPaymentsPaymentStatus.Expired,
            _ => NowPaymentsPaymentStatus.Unknown,
        };
    }
}
