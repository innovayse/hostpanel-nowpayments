using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Application.Interfaces;

/// <summary>
/// The calls this plugin makes to NOWPayments. The application layer depends on this port, never on the HTTP client
/// behind it.
/// </summary>
internal interface INowPaymentsApi
{
    /// <summary>
    /// Creates an invoice. NOWPayments answers with the hosted page the payer pays on.
    /// </summary>
    /// <param name="instruction">The payment to start; its order number becomes the invoice's order id.</param>
    /// <param name="currency">The fiat currency the invoice is priced in.</param>
    /// <param name="callbackUrl">The address NOWPayments sends payment notifications to.</param>
    /// <param name="options">The merchant's choices about how the invoice is priced and paid.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created invoice.</returns>
    Task<NowPaymentsInvoice> CreateInvoiceAsync(
        PaymentInstruction instruction,
        NowPaymentsCurrency currency,
        string callbackUrl,
        NowPaymentsInvoiceOptions options,
        CancellationToken ct);

    /// <summary>
    /// Makes one authenticated call that changes nothing, so a wrong API key or an unreachable NOWPayments shows up as
    /// a failure instead of passing unnoticed.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when NOWPayments accepted the key.</returns>
    Task CheckApiKeyAsync(CancellationToken ct);

    /// <summary>
    /// Asks for the smallest payment NOWPayments takes in a coin, so an invoice below it can be refused before the payer
    /// is sent to a page that cannot take it.
    /// </summary>
    /// <param name="coin">The coin code, as <see cref="NowPaymentsInvoiceOptions.PayCurrency"/> writes it.</param>
    /// <param name="currency">The fiat currency the minimum is wanted in.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The minimum in <paramref name="currency"/>, or <see langword="null"/> when NOWPayments gave none.</returns>
    Task<decimal?> GetMinimumAmountAsync(string coin, NowPaymentsCurrency currency, CancellationToken ct);

    /// <summary>
    /// Reads a payment.
    /// </summary>
    /// <param name="paymentId">The NOWPayments payment id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The payment.</returns>
    Task<NowPaymentsPayment> GetPaymentAsync(string paymentId, CancellationToken ct);
}
