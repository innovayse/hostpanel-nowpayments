using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Application;

/// <summary>
/// Turns a NOWPayments payment into the status the host understands.
/// </summary>
internal static class NowPaymentsPaymentStatusMapper
{
    /// <summary>
    /// Maps a payment. Only a finished payment with a readable invoiced amount and currency is paid. A partially paid
    /// payment is pending and never paid: the payer sent less than the price, and only a person can settle that. A
    /// refund that follows a finished payment is a reversal, which the SDK reports as its own state; a refund of a payment
    /// that never finished is declined. A failed payment is declined with the one reason NOWPayments lets the plugin
    /// state, a processing error, since it gives no cause of its own. Everything NOWPayments has not finished, and every status this
    /// plugin does not know, is pending, so an unknown word can never count as success. The raw status of the result is
    /// the name of the status that was read, never a word the server chose, whatever the state.
    /// </summary>
    /// <param name="payment">The payment as NOWPayments reports it.</param>
    /// <returns>The mapped status, with the payment id as transaction id and the invoiced amount when paid.</returns>
    public static GatewayPaymentStatus Map(NowPaymentsPayment payment)
    {
        ArgumentNullException.ThrowIfNull(payment);
        var status = payment.Status;
        var raw = status.ToString();
        return status switch
        {
            NowPaymentsPaymentStatus.Finished => MapFinished(payment, raw),
            NowPaymentsPaymentStatus.Refunded when payment.IsReversal
                => new GatewayPaymentStatus(GatewayPaymentState.Reversed, null, raw),
            NowPaymentsPaymentStatus.Failed
                => new GatewayPaymentStatus(GatewayPaymentState.Declined, null, raw)
                {
                    FailureReason = PaymentFailureReason.ProcessingError,
                },
            NowPaymentsPaymentStatus.Refunded or NowPaymentsPaymentStatus.Expired
                => new GatewayPaymentStatus(GatewayPaymentState.Declined, null, raw),
            NowPaymentsPaymentStatus.Waiting
                or NowPaymentsPaymentStatus.Confirming
                or NowPaymentsPaymentStatus.Confirmed
                or NowPaymentsPaymentStatus.Sending
                or NowPaymentsPaymentStatus.PartiallyPaid
                or NowPaymentsPaymentStatus.Unknown
                => new GatewayPaymentStatus(GatewayPaymentState.Pending, null, raw),
            _ => throw new ArgumentOutOfRangeException(nameof(payment), status, "Unmapped payment status."),
        };
    }

    /// <summary>
    /// Maps a finished payment; without an invoiced amount that is a whole number of minor units in a known currency it
    /// stays pending, never paid on trust.
    /// </summary>
    /// <param name="payment">The finished payment.</param>
    /// <param name="raw">The raw status for diagnostics.</param>
    /// <returns>Paid with the invoiced amount, or pending when the amount cannot be read.</returns>
    private static GatewayPaymentStatus MapFinished(NowPaymentsPayment payment, string raw)
    {
        var currency = NowPaymentsCurrencies.FromAlpha(payment.PriceCurrency);
        if (currency is null
            || payment.PriceAmount is not { } amount
            || NowPaymentsCurrencies.ToMinor(amount, currency) is not { } minor)
        {
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, raw);
        }

        return new GatewayPaymentStatus(
            GatewayPaymentState.Paid, payment.PaymentId, raw, minor, currency.Numeric);
    }
}
