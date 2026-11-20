namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain;

/// <summary>
/// What the merchant chose about how an invoice is priced and paid, apart from the payment itself: the settings that
/// are sent with every invoice.
/// </summary>
/// <param name="FixedRate">
/// Whether the exchange rate is fixed when the invoice is created (<c>is_fixed_rate</c>), so the amount the payer owes
/// in coins does not move with the market. Off by default, as at NOWPayments.
/// </param>
/// <param name="FeePaidByUser">
/// Whether the payer pays the network and conversion fees on top of the price (<c>is_fee_paid_by_user</c>), so the
/// merchant receives the full price. Off by default, as at NOWPayments.
/// </param>
/// <param name="PayCurrency">
/// The one coin the payer may pay in (<c>pay_currency</c>, for example <c>btc</c>), in lower case, or
/// <see langword="null"/> to let the payer choose among the coins the merchant enabled.
/// </param>
internal sealed record NowPaymentsInvoiceOptions(bool FixedRate, bool FeePaidByUser, string? PayCurrency)
{
    /// <summary>
    /// The shortest coin code accepted.
    /// </summary>
    private const int MinPayCurrencyLength = 2;

    /// <summary>
    /// The longest coin code accepted; NOWPayments writes the network into the code (<c>usdttrc20</c>).
    /// </summary>
    private const int MaxPayCurrencyLength = 20;

    /// <summary>
    /// Tells whether a text has the shape of a NOWPayments coin code: 2 to 20 lower-case ASCII letters or digits. The
    /// check is of the shape only; NOWPayments refuses a coin the merchant has not enabled when the invoice is created.
    /// </summary>
    /// <param name="code">The text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the text can be sent as <see cref="PayCurrency"/>.</returns>
    public static bool IsPayCurrencyCode(string? code)
    {
        return code is { Length: >= MinPayCurrencyLength and <= MaxPayCurrencyLength }
            && code.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c));
    }
}
