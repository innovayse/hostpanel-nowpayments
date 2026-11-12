using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Dtos;

/// <summary>
/// An invoice as <c>POST /v1/invoice</c> answers; only the page the payer is sent to is read.
/// </summary>
/// <param name="InvoiceUrl">The hosted page the payer is sent to.</param>
internal sealed record NowPaymentsInvoiceWire([property: JsonPropertyName("invoice_url")] string? InvoiceUrl)
{
    /// <summary>
    /// Converts the wire invoice into the plugin's own invoice.
    /// </summary>
    /// <returns>The invoice.</returns>
    public NowPaymentsInvoice ToDomain()
    {
        return new NowPaymentsInvoice(InvoiceUrl);
    }
}
