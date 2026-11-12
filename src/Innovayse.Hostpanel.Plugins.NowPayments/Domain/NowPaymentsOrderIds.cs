using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain;

/// <summary>
/// Rules for the order number the plugin uses as the gateway order id. It is the key a payment is stored under, so it
/// must fit the plugin store's key rules.
/// </summary>
internal static class NowPaymentsOrderIds
{
    /// <summary>
    /// The longest order number accepted, so the stored key with its prefix stays within the store's 200 characters.
    /// </summary>
    public const int MaxLength = 150;

    /// <summary>
    /// Tells whether an order number can be used as the gateway order id.
    /// </summary>
    /// <param name="orderNumber">The order number; may be <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="true"/> for 1 to 150 ASCII letters, digits, <c>.</c>, <c>-</c>, <c>_</c> or <c>:</c>.
    /// </returns>
    public static bool IsValid([NotNullWhen(true)] string? orderNumber)
    {
        return orderNumber is { Length: > 0 and <= MaxLength } && orderNumber.All(IsKeyCharacter);
    }

    /// <summary>
    /// Tells whether a character may appear in a plugin store key.
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>
    /// <see langword="true"/> for an ASCII letter or digit, or <c>.</c>, <c>-</c>, <c>_</c> or <c>:</c>.
    /// </returns>
    private static bool IsKeyCharacter(char c)
    {
        return char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or ':';
    }
}
