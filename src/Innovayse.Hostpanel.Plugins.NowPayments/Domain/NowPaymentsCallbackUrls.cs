namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain;

/// <summary>
/// Builds the address NOWPayments sends payment notifications to.
/// </summary>
internal static class NowPaymentsCallbackUrls
{
    /// <summary>
    /// Builds the host's public address of a plugin callback route, <c>/api/plugins/{id}/callback{route}</c>, on the
    /// origin of an address the host handed over (the payer's return address, which lives on the panel).
    /// </summary>
    /// <param name="panelAddress">An absolute address on the panel.</param>
    /// <param name="pluginId">The plugin id.</param>
    /// <param name="route">The callback route declared in <c>plugin.json</c>, starting with a slash.</param>
    /// <returns>The absolute callback address.</returns>
    public static string For(Uri panelAddress, string pluginId, string route)
    {
        ArgumentNullException.ThrowIfNull(panelAddress);
        return $"{panelAddress.GetLeftPart(UriPartial.Authority)}/api/plugins/{pluginId}/callback{route}";
    }
}
