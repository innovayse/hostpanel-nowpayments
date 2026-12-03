namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

/// <summary>
/// The calls this plugin makes to NOWPayments, so a log line, an exception message and a caller agree on them. Values
/// start at 1.
/// </summary>
internal enum NowPaymentsOperation
{
    /// <summary>
    /// Creating the invoice the payer pays.
    /// </summary>
    CreateInvoice = 1,

    /// <summary>
    /// Reading a payment.
    /// </summary>
    GetPayment = 2,

    /// <summary>
    /// Checking that the API key is accepted.
    /// </summary>
    CheckApiKey = 3,

    /// <summary>
    /// Asking for the smallest payment of a coin.
    /// </summary>
    GetMinimumAmount = 4,
}
