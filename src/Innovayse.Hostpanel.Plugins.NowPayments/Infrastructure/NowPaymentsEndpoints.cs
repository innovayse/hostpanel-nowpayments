using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure;

/// <summary>
/// The NOWPayments REST endpoints this plugin calls.
/// </summary>
internal static class NowPaymentsEndpoints
{
    /// <summary>
    /// The host of the sandbox environment.
    /// </summary>
    public const string SandboxBaseAddress = "https://api-sandbox.nowpayments.io";

    /// <summary>
    /// The host of the live environment.
    /// </summary>
    public const string LiveBaseAddress = "https://api.nowpayments.io";

    /// <summary>
    /// Create-invoice endpoint.
    /// </summary>
    public const string Invoice = "/v1/invoice";

    /// <summary>
    /// The endpoint that lists the coins the merchant enabled; it needs the API key and changes nothing, so it tells
    /// whether the key is accepted.
    /// </summary>
    public const string AuthenticatedProbe = "/v1/merchant/coins";

    /// <summary>
    /// Gets the host of an environment.
    /// </summary>
    /// <param name="mode">The environment.</param>
    /// <returns>The base address, without a trailing slash.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string BaseAddress(NowPaymentsMode mode)
    {
        return mode switch
        {
            NowPaymentsMode.Sandbox => SandboxBaseAddress,
            NowPaymentsMode.Live => LiveBaseAddress,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown NOWPayments mode."),
        };
    }

    /// <summary>
    /// Gets the path of one payment.
    /// </summary>
    /// <param name="paymentId">The NOWPayments payment id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Payment(string paymentId)
    {
        return $"/v1/payment/{Uri.EscapeDataString(paymentId)}";
    }
}
