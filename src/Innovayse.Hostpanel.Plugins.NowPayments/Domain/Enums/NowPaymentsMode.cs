namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

/// <summary>
/// Which NOWPayments environment the plugin talks to, chosen by the <c>sandbox</c> setting. Values start at 1; 0 is not
/// a mode.
/// </summary>
internal enum NowPaymentsMode
{
    /// <summary>
    /// NOWPayments' test environment: sandbox keys, no real coins.
    /// </summary>
    Sandbox = 1,

    /// <summary>
    /// NOWPayments' production environment: live keys and real coins.
    /// </summary>
    Live = 2,
}
