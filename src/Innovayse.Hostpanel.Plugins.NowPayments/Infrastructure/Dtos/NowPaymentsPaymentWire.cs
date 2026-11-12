using System.Globalization;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Dtos;

/// <summary>
/// A payment as NOWPayments writes it, both in a payment lookup and in an IPN notification body (the two share one
/// shape).
/// </summary>
/// <param name="PaymentId">The payment id, written as a number or a string.</param>
/// <param name="PaymentStatus">The status word, for example <c>partially_paid</c>.</param>
/// <param name="OrderId">The order id the invoice was created with.</param>
/// <param name="PriceAmount">The invoiced amount in <paramref name="PriceCurrency"/>.</param>
/// <param name="PriceCurrency">The invoiced currency code, in lower case.</param>
/// <param name="UpdatedAt">When NOWPayments last changed the payment, an ISO 8601 time.</param>
internal sealed record NowPaymentsPaymentWire(
    [property: JsonPropertyName("payment_id")]
    [property: JsonConverter(typeof(NowPaymentsFlexibleStringConverter))]
    string? PaymentId,
    [property: JsonPropertyName("payment_status")] string? PaymentStatus,
    [property: JsonPropertyName("order_id")]
    [property: JsonConverter(typeof(NowPaymentsFlexibleStringConverter))]
    string? OrderId,
    [property: JsonPropertyName("price_amount")]
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    decimal? PriceAmount,
    [property: JsonPropertyName("price_currency")] string? PriceCurrency,
    [property: JsonPropertyName("updated_at")] string? UpdatedAt)
{
    /// <summary>
    /// Converts the wire payment into the plugin's own payment. A payment without a numeric id, a usable order number,
    /// a status word or a readable update time cannot be tied to an order or ordered against another report, so it is
    /// not converted.
    /// </summary>
    /// <returns>The payment, or <see langword="null"/> when a field the plugin needs is missing or malformed.</returns>
    public NowPaymentsPayment? ToDomain()
    {
        var styles = DateTimeStyles.AssumeUniversal;
        if (string.IsNullOrEmpty(PaymentId)
            || !PaymentId.All(char.IsAsciiDigit)
            || !NowPaymentsOrderIds.IsValid(OrderId)
            || !NowPaymentsPayment.IsStatusWord(PaymentStatus)
            || (PriceCurrency is not null && !NowPaymentsCurrencies.IsCode(PriceCurrency))
            || !DateTimeOffset.TryParse(UpdatedAt, CultureInfo.InvariantCulture, styles, out var updatedAt))
        {
            return null;
        }

        return new NowPaymentsPayment(
            OrderId, PaymentId, PaymentStatus, PriceAmount, PriceCurrency?.ToUpperInvariant(), updatedAt);
    }
}
