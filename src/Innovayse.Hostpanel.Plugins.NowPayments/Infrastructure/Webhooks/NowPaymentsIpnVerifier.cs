using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;

/// <summary>
/// Checks the <c>x-nowpayments-sig</c> signature of an IPN notification: the lower-case hexadecimal HMAC SHA-512, keyed
/// with the IPN secret, of the notification body rewritten by one of the documented signing schemes
/// (<see cref="NowPaymentsCanonicalJson"/>).
/// </summary>
internal static class NowPaymentsIpnVerifier
{
    /// <summary>The name of the header that carries the signature.</summary>
    public const string SignatureHeader = "x-nowpayments-sig";

    /// <summary>Tells whether a notification is genuine.</summary>
    /// <param name="ipnSecret">The IPN secret saved in the plugin settings.</param>
    /// <param name="signature">The value of the signature header; may be <see langword="null"/> when the header was missing.</param>
    /// <param name="body">The notification body exactly as received; it is untrusted, whatever it holds.</param>
    /// <returns>
    /// <see langword="true"/> only when the signature matches the text of one of the schemes. A missing signature, a body that
    /// is not JSON or holds a number JavaScript could not have written, and a mismatch are all <see langword="false"/>, and
    /// never an exception. Each comparison takes the same time whatever the first differing character is.
    /// </returns>
    public static bool IsAuthentic(string ipnSecret, string? signature, string body)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ipnSecret);
        ArgumentNullException.ThrowIfNull(body);
        if (string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        var received = Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant());
        var key = Encoding.UTF8.GetBytes(ipnSecret);

        // Every scheme is tried without stopping at the first match, so the time does not tell which one the sender used.
        var authentic = false;
        foreach (var scheme in Enum.GetValues<NowPaymentsSigningScheme>())
        {
            authentic |= MatchesScheme(key, received, body, scheme);
        }

        return authentic;
    }

    /// <summary>Tells whether the received signature is the digest of the body rewritten by one scheme.</summary>
    /// <param name="key">The IPN secret bytes.</param>
    /// <param name="received">The received signature, lower-case ASCII.</param>
    /// <param name="body">The notification body.</param>
    /// <param name="scheme">The scheme to rewrite it by.</param>
    /// <returns><see langword="true"/> when they match; <see langword="false"/> when they differ or the body cannot be rewritten.</returns>
    private static bool MatchesScheme(byte[] key, byte[] received, string body, NowPaymentsSigningScheme scheme)
    {
        string canonical;
        try
        {
            canonical = NowPaymentsCanonicalJson.Canonicalize(body, scheme);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return false;
        }

        var hash = HMACSHA512.HashData(key, Encoding.UTF8.GetBytes(canonical));
        var expected = Encoding.ASCII.GetBytes(Convert.ToHexString(hash).ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(expected, received);
    }
}
