using System.Globalization;
using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain;

/// <summary>
/// The fiat currencies an invoice can be priced in and the conversion between the host's minor units and decimal
/// amounts.
/// </summary>
internal static class NowPaymentsCurrencies
{
    /// <summary>
    /// The number of letters in an alphabetic currency code.
    /// </summary>
    private const int CodeLength = 3;

    /// <summary>
    /// Every fiat currency the plugin offers.
    /// </summary>
    internal static readonly IReadOnlyList<NowPaymentsCurrency> All =
    [
        new("AUD", "036"),
        new("BRL", "986"),
        new("CAD", "124"),
        new("CHF", "756"),
        new("CNY", "156"),
        new("CZK", "203"),
        new("DKK", "208"),
        new("EUR", "978"),
        new("GBP", "826"),
        new("HKD", "344"),
        new("INR", "356"),
        new("JPY", "392"),
        new("MXN", "484"),
        new("NOK", "578"),
        new("NZD", "554"),
        new("PLN", "985"),
        new("RUB", "643"),
        new("SEK", "752"),
        new("SGD", "702"),
        new("TRY", "949"),
        new("UAH", "980"),
        new("USD", "840"),
        new("ZAR", "710"),
    ];

    /// <summary>
    /// Tells whether a text has the shape of an alphabetic currency code: exactly three ASCII letters.
    /// </summary>
    /// <param name="code">The text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for three ASCII letters, in any case.</returns>
    public static bool IsCode(string? code)
    {
        return code is { Length: CodeLength } && code.All(char.IsAsciiLetter);
    }

    /// <summary>
    /// Finds a currency by its alphabetic code.
    /// </summary>
    /// <param name="alpha">The code, in any case; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when it is not offered.</returns>
    public static NowPaymentsCurrency? FromAlpha(string? alpha)
    {
        return All.FirstOrDefault(c => string.Equals(c.Alpha, alpha, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Finds a currency by the ISO 4217 numeric code the host uses.
    /// </summary>
    /// <param name="numeric">The three-digit code; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when it is not offered.</returns>
    public static NowPaymentsCurrency? FromNumeric(string? numeric)
    {
        return All.FirstOrDefault(c => string.Equals(c.Numeric, numeric, StringComparison.Ordinal));
    }

    /// <summary>
    /// Writes an amount in minor units as the decimal amount NOWPayments takes as <c>price_amount</c>, with the digits of
    /// the currency's minor unit from <see cref="PluginMoney"/>.
    /// </summary>
    /// <param name="amountMinor">The amount in the host's minor units; positive.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <returns>The amount in major units, exact.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is zero or negative.</exception>
    public static decimal ToAmount(long amountMinor, NowPaymentsCurrency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amountMinor);

        return decimal.Parse(PluginMoney.ToDecimalText(amountMinor, currency.Alpha), CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Reads a decimal amount back into minor units without rounding: an amount with a fraction of a minor unit is not
    /// a price the plugin charged, so it is not read.
    /// </summary>
    /// <param name="amount">The amount in major units.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <returns>
    /// The amount in minor units, or <see langword="null"/> when it is not a whole number of minor units or does not
    /// fit.
    /// </returns>
    public static long? ToMinor(decimal amount, NowPaymentsCurrency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);

        try
        {
            return PluginMoney.ToMinorUnits(amount.ToString(CultureInfo.InvariantCulture), currency.Alpha);
        }
        catch (Exception error) when (error is FormatException or OverflowException)
        {
            return null;
        }
    }
}
