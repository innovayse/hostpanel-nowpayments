using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure;

/// <summary>
/// Builds the JSON bodies this plugin sends to NOWPayments.
/// </summary>
internal static class NowPaymentsRequests
{
    /// <summary>
    /// Builds the body that creates an invoice.
    /// </summary>
    /// <param name="instruction">The payment to start; its order number becomes the invoice's order id.</param>
    /// <param name="currency">The fiat currency the invoice is priced in.</param>
    /// <param name="callbackUrl">The address payment notifications are sent to.</param>
    /// <param name="options">The merchant's choices about how the invoice is priced and paid.</param>
    /// <returns>The JSON text.</returns>
    public static string CreateInvoice(
        PaymentInstruction instruction,
        NowPaymentsCurrency currency,
        string callbackUrl,
        NowPaymentsInvoiceOptions options)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(currency);
        ArgumentNullException.ThrowIfNull(options);

        var description = string.IsNullOrWhiteSpace(instruction.Description) ? null : instruction.Description.Trim();
        var wire = new NowPaymentsCreateInvoiceWire(
            NowPaymentsCurrencies.ToAmount(instruction.AmountMinor, currency),
            currency.Alpha.ToLowerInvariant(),
            instruction.OrderNumber,
            description,
            callbackUrl,
            instruction.ReturnUrl,
            instruction.ReturnUrl,
            instruction.ReturnUrl,
            options.PayCurrency,
            options.FixedRate ? true : null,
            options.FeePaidByUser ? true : null);
        return JsonSerializer.Serialize(wire);
    }
}
