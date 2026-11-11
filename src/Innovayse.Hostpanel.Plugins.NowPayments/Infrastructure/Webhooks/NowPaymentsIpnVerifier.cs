using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;

/// <summary>
/// Checks the <c>x-nowpayments-sig</c> signature of an IPN notification: the lower-case hexadecimal HMAC SHA-512, keyed
/// with the IPN secret, of the notification body with its keys sorted (<see cref="NowPaymentsCanonicalJson"/>).
/// </summary>
internal static class NowPaymentsIpnVerifier
{
    /// <summary>The name of the header that carries the signature.</summary>
    public const string SignatureHeader = "x-nowpayments-sig";

    /// <summary>Tells whether a notification is genuine.</summary>
    /// <param name="ipnSecret">The IPN secret saved in the plugin settings.</param>
    /// <param name="signature">The value of the signature header; may be <see langword="null"/> when the header was missing.</param>
    /// <param name="body">The notification body exactly as received.</param>
    /// <returns>
    /// <see langword="true"/> only when the signature matches. A missing signature, a body that is not JSON and a mismatch are
    /// all <see langword="false"/>. The comparison takes the same time whatever the first differing character is.
    /// </returns>
    public static bool IsAuthentic(string ipnSecret, string? signature, string body)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ipnSecret);
        ArgumentNullException.ThrowIfNull(body);
        if (string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        string canonical;
        try
        {
            canonical = NowPaymentsCanonicalJson.Canonicalize(body);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return false;
        }

        var hash = HMACSHA512.HashData(Encoding.UTF8.GetBytes(ipnSecret), Encoding.UTF8.GetBytes(canonical));
        var expected = Encoding.ASCII.GetBytes(Convert.ToHexString(hash).ToLowerInvariant());
        var received = Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(expected, received);
    }
}
