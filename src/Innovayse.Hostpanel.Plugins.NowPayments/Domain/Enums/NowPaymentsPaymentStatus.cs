namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

/// <summary>
/// The status of a NOWPayments payment (<c>waiting</c>, <c>partially_paid</c> and so on). Read with
/// <see cref="NowPaymentsStatusWords.ParseStatus"/>. Values start at 1.
/// </summary>
internal enum NowPaymentsPaymentStatus
{
    /// <summary>
    /// A status this plugin does not know; treated as not finished and never as paid.
    /// </summary>
    Unknown = 1,

    /// <summary>
    /// Waiting for the payer to send the coins; the first status of every payment.
    /// </summary>
    Waiting = 2,

    /// <summary>
    /// The transaction was seen on the blockchain and is being confirmed.
    /// </summary>
    Confirming = 3,

    /// <summary>
    /// The blockchain confirmed the transaction.
    /// </summary>
    Confirmed = 4,

    /// <summary>
    /// NOWPayments is sending the funds on to the merchant's wallet.
    /// </summary>
    Sending = 5,

    /// <summary>
    /// The payer sent less than the price. Never paid: the merchant settles it by hand.
    /// </summary>
    PartiallyPaid = 6,

    /// <summary>
    /// The funds reached the merchant's wallet; the payment is complete.
    /// </summary>
    Finished = 7,

    /// <summary>
    /// The payment failed.
    /// </summary>
    Failed = 8,

    /// <summary>
    /// The funds were returned to the payer.
    /// </summary>
    Refunded = 9,

    /// <summary>
    /// The payer did not send the coins within the time window.
    /// </summary>
    Expired = 10,
}
