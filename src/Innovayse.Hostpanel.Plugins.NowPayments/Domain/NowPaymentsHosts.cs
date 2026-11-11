using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain;

/// <summary>Recognises addresses that belong to NOWPayments, so a payer is never redirected to a foreign one.</summary>
internal static class NowPaymentsHosts
{
    /// <summary>The registrable domain every NOWPayments page lives under.</summary>
    private const string Domain = "nowpayments.io";

    /// <summary>Tells whether an address is an <c>https</c> URL on <c>nowpayments.io</c> or one of its subdomains.</summary>
    /// <param name="url">The address to check; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when it is a NOWPayments https address.</returns>
    public static bool IsNowPaymentsHttpsUrl([NotNullWhen(true)] string? url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && (uri.Host.Equals(Domain, StringComparison.OrdinalIgnoreCase)
                || uri.Host.EndsWith("." + Domain, StringComparison.OrdinalIgnoreCase));
    }
}
