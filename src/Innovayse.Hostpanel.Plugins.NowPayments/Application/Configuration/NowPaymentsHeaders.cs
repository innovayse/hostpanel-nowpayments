namespace Innovayse.Hostpanel.Plugins.NowPayments.Application.Configuration;

/// <summary>
/// The names of the HTTP headers NOWPayments uses on the notifications it sends.
/// </summary>
internal static class NowPaymentsHeaders
{
    /// <summary>
    /// The header that carries the signature of an IPN notification.
    /// </summary>
    public const string Signature = "x-nowpayments-sig";
}
