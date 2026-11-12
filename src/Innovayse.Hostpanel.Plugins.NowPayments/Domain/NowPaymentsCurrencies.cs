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
    private static readonly NowPaymentsCurrency[] Supported =
    [
        new("AUD", "036", 2),
        new("BRL", "986", 2),
        new("CAD", "124", 2),
        new("CHF", "756", 2),
        new("CNY", "156", 2),
        new("CZK", "203", 2),
        new("DKK", "208", 2),
        new("EUR", "978", 2),
        new("GBP", "826", 2),
        new("HKD", "344", 2),
        new("INR", "356", 2),
        new("JPY", "392", 0),
        new("MXN", "484", 2),
        new("NOK", "578", 2),
        new("NZD", "554", 2),
        new("PLN", "985", 2),
        new("RUB", "643", 2),
        new("SEK", "752", 2),
        new("SGD", "702", 2),
        new("TRY", "949", 2),
        new("UAH", "980", 2),
        new("USD", "840", 2),
        new("ZAR", "710", 2),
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
        return Supported.FirstOrDefault(c => string.Equals(c.Alpha, alpha, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Writes an amount in minor units as the decimal amount NOWPayments takes as <c>price_amount</c>.
    /// </summary>
    /// <param name="amountMinor">The amount in the host's minor units; positive.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <returns>The amount in major units, exact.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is zero or negative.</exception>
    public static decimal ToAmount(long amountMinor, NowPaymentsCurrency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        if (amountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amountMinor), amountMinor, "An amount must be positive.");
        }

        return amountMinor / Pow10(currency.MinorExponent);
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
        var scale = Pow10(currency.MinorExponent);

        // Checked before the multiplication, which would overflow a decimal for an absurd amount.
        if (Math.Abs(amount) > long.MaxValue / scale)
        {
            return null;
        }

        var scaled = amount * scale;
        return scaled == decimal.Truncate(scaled) ? (long)scaled : null;
    }

    /// <summary>
    /// Gets ten to the power of a small non-negative exponent as an exact decimal.
    /// </summary>
    /// <param name="exponent">The exponent.</param>
    /// <returns>The power.</returns>
    private static decimal Pow10(int exponent)
    {
        var result = 1m;
        for (var i = 0; i < exponent; i++)
        {
            result *= 10m;
        }

        return result;
    }
}
