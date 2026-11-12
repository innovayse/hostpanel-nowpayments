using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Interfaces;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;

/// <summary>
/// Checks the <c>x-nowpayments-sig</c> signature of an IPN notification: the lower-case hexadecimal HMAC SHA-512, keyed
/// with the IPN secret, of the notification body with its keys sorted recursively and written compactly
/// (<see cref="NowPaymentsCanonicalJson"/>). The scheme is the one in NOWPayments' own examples, the "Instant payment
/// notifications (IPN)" section of its API documentation,
/// <c>https://documenter.getpostman.com/view/7907941/2s93JusNJt</c>.
/// </summary>
internal sealed class NowPaymentsIpnVerifier : INowPaymentsIpnVerifier
{
    /// <inheritdoc/>
    /// <remarks>
    /// A missing signature, a body that is not JSON or holds a number JavaScript could not have written (such as
    /// <c>1e999</c>), a string that cannot be read as text and a mismatch are all <see langword="false"/>, and never an
    /// exception. The comparison takes the same time whatever the first differing character is.
    /// </remarks>
    public bool IsAuthentic(string ipnSecret, string? signature, string body)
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
        catch (JsonException)
        {
            // The body is not JSON, or holds a number no signer could have written.
            return false;
        }
        catch (InvalidOperationException)
        {
            // A string in the body cannot be read as text.
            return false;
        }

        var hash = HMACSHA512.HashData(Encoding.UTF8.GetBytes(ipnSecret), Encoding.UTF8.GetBytes(canonical));
        var expected = Encoding.ASCII.GetBytes(Convert.ToHexString(hash).ToLowerInvariant());
        var received = Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(expected, received);
    }
}
