namespace Innovayse.Hostpanel.Plugins.NowPayments.Application.Configuration;

/// <summary>
/// The setting keys of this plugin, exactly as <c>plugin.json</c> declares them.
/// </summary>
internal static class NowPaymentsConfigKeys
{
    /// <summary>
    /// The API key of the NOWPayments account; stored encrypted by the host.
    /// </summary>
    public const string ApiKey = "api_key";

    /// <summary>
    /// The IPN secret that signs payment notifications; stored encrypted by the host.
    /// </summary>
    public const string IpnSecret = "ipn_secret";

    /// <summary>
    /// The environment switch: <c>true</c> for the sandbox, <c>false</c> for live.
    /// </summary>
    public const string Sandbox = "sandbox";

    /// <summary>
    /// The alphabetic ISO 4217 fiat currency invoices are priced in.
    /// </summary>
    public const string Currency = "currency";
}
