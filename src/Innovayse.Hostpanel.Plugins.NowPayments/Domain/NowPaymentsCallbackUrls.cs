namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain;

/// <summary>
/// Builds the address NOWPayments sends payment notifications to.
/// </summary>
internal static class NowPaymentsCallbackUrls
{
    /// <summary>
    /// Builds the address of a callback route. A host that states where it serves the plugin's callback routes is
    /// believed and the route is appended to that base; a host that does not (an older one) leaves the address to be
    /// built on the origin of an address it handed over, the payer's return address, which lives on the panel.
    /// </summary>
    /// <param name="callbackBaseUrl">
    /// The public base of the plugin's callback routes the host stated, or <see langword="null"/> when it did not.
    /// </param>
    /// <param name="panelAddress">An absolute address on the panel, used only when there is no base.</param>
    /// <param name="pluginId">The plugin id, used only when there is no base.</param>
    /// <param name="route">The callback route declared in <c>plugin.json</c>, starting with a slash.</param>
    /// <returns>The absolute callback address.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="callbackBaseUrl"/> is set but is not an absolute <c>https</c> address without user info, query
    /// or fragment.
    /// </exception>
    public static string For(string? callbackBaseUrl, Uri panelAddress, string pluginId, string route)
    {
        ArgumentNullException.ThrowIfNull(panelAddress);

        if (callbackBaseUrl is null)
        {
            return $"{panelAddress.GetLeftPart(UriPartial.Authority)}/api/plugins/{pluginId}/callback{route}";
        }

        if (!Uri.TryCreate(callbackBaseUrl, UriKind.Absolute, out var baseUri)
            || baseUri.Scheme != Uri.UriSchemeHttps
            || baseUri.UserInfo.Length > 0
            || baseUri.Query.Length > 0
            || baseUri.Fragment.Length > 0)
        {
            throw new ArgumentException(
                "The callback base URL must be an absolute https address without user info, query or fragment.",
                nameof(callbackBaseUrl));
        }

        return $"{callbackBaseUrl.TrimEnd('/')}{route}";
    }
}
