using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Dtos;

/// <summary>
/// The body of <c>POST /v1/invoice</c>.
/// </summary>
/// <param name="PriceAmount">The amount the payer owes, in <paramref name="PriceCurrency"/>.</param>
/// <param name="PriceCurrency">The fiat currency code, in lower case.</param>
/// <param name="OrderId">The merchant's order number, echoed back in every notification.</param>
/// <param name="OrderDescription">A free-form description, or <see langword="null"/> to leave it out.</param>
/// <param name="IpnCallbackUrl">The address payment notifications are sent to.</param>
/// <param name="SuccessUrl">Where the payer returns after a successful payment.</param>
/// <param name="CancelUrl">Where the payer returns after a failed payment.</param>
/// <param name="PartiallyPaidUrl">Where the payer returns after a partial payment.</param>
/// <param name="PayCurrency">
/// The one coin the payer may pay in, in lower case, or <see langword="null"/> to leave the choice to the payer.
/// </param>
/// <param name="IsFixedRate">
/// <see langword="true"/> to fix the exchange rate at creation, or <see langword="null"/> to leave it out.
/// </param>
/// <param name="IsFeePaidByUser">
/// <see langword="true"/> to let the payer pay the fees on top of the price, or <see langword="null"/> to leave it out.
/// </param>
internal sealed record NowPaymentsCreateInvoiceWire(
    [property: JsonPropertyName("price_amount")] decimal PriceAmount,
    [property: JsonPropertyName("price_currency")] string PriceCurrency,
    [property: JsonPropertyName("order_id")] string OrderId,
    [property: JsonPropertyName("order_description")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? OrderDescription,
    [property: JsonPropertyName("ipn_callback_url")] string IpnCallbackUrl,
    [property: JsonPropertyName("success_url")] string SuccessUrl,
    [property: JsonPropertyName("cancel_url")] string CancelUrl,
    [property: JsonPropertyName("partially_paid_url")] string PartiallyPaidUrl,
    [property: JsonPropertyName("pay_currency")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? PayCurrency,
    [property: JsonPropertyName("is_fixed_rate")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    bool? IsFixedRate,
    [property: JsonPropertyName("is_fee_paid_by_user")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    bool? IsFeePaidByUser);
