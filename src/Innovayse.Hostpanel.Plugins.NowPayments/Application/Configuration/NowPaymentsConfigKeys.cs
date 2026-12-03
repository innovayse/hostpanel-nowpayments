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

    /// <summary>
    /// Whether the exchange rate of an invoice is fixed when it is created; <c>true</c> or <c>false</c>, off when empty.
    /// </summary>
    public const string FixedRate = "fixed_rate";

    /// <summary>
    /// Whether the payer pays the fees on top of the price; <c>true</c> or <c>false</c>, off when empty.
    /// </summary>
    public const string FeePaidByUser = "fee_paid_by_user";

    /// <summary>
    /// The one coin the payer may pay in, as NOWPayments writes it (for example <c>btc</c>); empty lets the payer choose.
    /// </summary>
    public const string PayCurrency = "pay_currency";

    /// <summary>
    /// Whether invoices in any currency the plugin offers are accepted, each priced in its own currency, and not only
    /// in the one the <see cref="Currency"/> setting names; <c>true</c> or <c>false</c>, off when empty.
    /// </summary>
    public const string AcceptAnyCurrency = "accept_any_currency";
}
