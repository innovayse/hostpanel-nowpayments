using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Application;

/// <summary>Turns a NOWPayments payment into the status the host understands.</summary>
internal static class NowPaymentsPaymentStatusMapper
{
    /// <summary>
    /// Maps a payment. Only a finished payment with a readable invoiced amount and currency is paid. A partially paid
    /// payment is pending and never paid: the payer sent less than the price, and only a person can settle that. A refunded
    /// payment is declined, as the SDK defines. Everything NOWPayments has not finished, and every status this plugin does
    /// not know, is pending, so an unknown word can never count as success. The raw status of the result is NOWPayments' own
    /// word, whatever the state.
    /// </summary>
    /// <param name="payment">The payment as NOWPayments reports it.</param>
    /// <returns>The mapped status, with the payment id as transaction id and the invoiced amount when paid.</returns>
    public static GatewayPaymentStatus Map(NowPaymentsPayment payment)
    {
        ArgumentNullException.ThrowIfNull(payment);
        return payment.Status switch
        {
            NowPaymentsPaymentStatus.Finished => MapFinished(payment),
            NowPaymentsPaymentStatus.Failed or NowPaymentsPaymentStatus.Refunded or NowPaymentsPaymentStatus.Expired
                => new GatewayPaymentStatus(GatewayPaymentState.Declined, null, payment.RawStatus),
            NowPaymentsPaymentStatus.Waiting
                or NowPaymentsPaymentStatus.Confirming
                or NowPaymentsPaymentStatus.Confirmed
                or NowPaymentsPaymentStatus.Sending
                or NowPaymentsPaymentStatus.PartiallyPaid
                or NowPaymentsPaymentStatus.Unknown
                => new GatewayPaymentStatus(GatewayPaymentState.Pending, null, payment.RawStatus),
            _ => throw new ArgumentOutOfRangeException(nameof(payment), payment.Status, "Unmapped payment status."),
        };
    }

    /// <summary>
    /// Maps a finished payment; without an invoiced amount that is a whole number of minor units in a known currency it
    /// stays pending, never paid on trust.
    /// </summary>
    /// <param name="payment">The finished payment.</param>
    /// <returns>Paid with the invoiced amount, or pending when the amount cannot be read.</returns>
    private static GatewayPaymentStatus MapFinished(NowPaymentsPayment payment)
    {
        var currency = NowPaymentsCurrencies.FromAlpha(payment.PriceCurrency);
        if (currency is null
            || payment.PriceAmount is not { } amount
            || NowPaymentsCurrencies.ToMinor(amount, currency) is not { } minor)
        {
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, payment.RawStatus);
        }

        return new GatewayPaymentStatus(GatewayPaymentState.Paid, payment.PaymentId, payment.RawStatus, minor, currency.Numeric);
    }
}
