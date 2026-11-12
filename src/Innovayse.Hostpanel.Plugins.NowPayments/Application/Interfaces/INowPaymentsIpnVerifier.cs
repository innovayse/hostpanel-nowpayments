namespace Innovayse.Hostpanel.Plugins.NowPayments.Application.Interfaces;

/// <summary>
/// Checks that an IPN notification really comes from NOWPayments. The application layer depends on this port, never on
/// the cryptography behind it.
/// </summary>
internal interface INowPaymentsIpnVerifier
{
    /// <summary>
    /// Tells whether a notification is genuine.
    /// </summary>
    /// <param name="ipnSecret">The IPN secret saved in the plugin settings.</param>
    /// <param name="signature">
    /// The value of the signature header; may be <see langword="null"/> when the header was missing.
    /// </param>
    /// <param name="body">The notification body exactly as received; it is untrusted, whatever it holds.</param>
    /// <returns>
    /// <see langword="true"/> only when the signature matches; a missing signature and a body that cannot be read are
    /// <see langword="false"/>, never an exception.
    /// </returns>
    bool IsAuthentic(string ipnSecret, string? signature, string body);
}
