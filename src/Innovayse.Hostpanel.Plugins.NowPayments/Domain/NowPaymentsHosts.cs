using System.Diagnostics.CodeAnalysis;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain;

/// <summary>
/// Recognises the invoice pages of NOWPayments, so a payer is never redirected to a foreign address.
/// </summary>
internal static class NowPaymentsHosts
{
    /// <summary>
    /// The host of the live invoice page.
    /// </summary>
    private const string LiveHost = "nowpayments.io";

    /// <summary>
    /// The host of the sandbox invoice page.
    /// </summary>
    private const string SandboxHost = "sandbox.nowpayments.io";

    /// <summary>
    /// Tells whether an address is an <c>https</c> invoice page on the host of the given environment, and no other
    /// host.
    /// </summary>
    /// <param name="url">The address to check; may be <see langword="null"/>.</param>
    /// <param name="mode">The environment the invoice was created in.</param>
    /// <returns>
    /// <see langword="true"/> when it is an https address on exactly that environment's invoice host.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static bool IsInvoiceUrl([NotNullWhen(true)] string? url, NowPaymentsMode mode)
    {
        var host = mode switch
        {
            NowPaymentsMode.Sandbox => SandboxHost,
            NowPaymentsMode.Live => LiveHost,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown NOWPayments mode."),
        };
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.Host.Equals(host, StringComparison.OrdinalIgnoreCase);
    }
}
