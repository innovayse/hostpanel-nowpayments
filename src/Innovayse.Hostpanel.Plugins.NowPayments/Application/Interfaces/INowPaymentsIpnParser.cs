using Innovayse.Hostpanel.Plugins.NowPayments.Domain;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Application.Interfaces;

/// <summary>
/// Reads the payment out of an IPN notification body. The application layer depends on this port, never on the JSON
/// behind it.
/// </summary>
internal interface INowPaymentsIpnParser
{
    /// <summary>
    /// Reads a notification body that has already been verified.
    /// </summary>
    /// <param name="body">The body as received.</param>
    /// <returns>
    /// The payment, or <see langword="null"/> when the body is not a payment the plugin can tie to an order.
    /// </returns>
    NowPaymentsPayment? Parse(string body);
}
