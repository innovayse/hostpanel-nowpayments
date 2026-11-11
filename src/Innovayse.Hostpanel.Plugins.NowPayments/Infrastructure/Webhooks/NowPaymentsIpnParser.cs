using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;

/// <summary>Reads the payment out of an IPN notification body that has already been verified.</summary>
internal static class NowPaymentsIpnParser
{
    /// <summary>Reads a notification.</summary>
    /// <param name="body">The body as received.</param>
    /// <returns>The payment, or <see langword="null"/> when the body is not a payment the plugin can tie to an order.</returns>
    public static NowPaymentsPayment? Parse(string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        try
        {
            return JsonSerializer.Deserialize<NowPaymentsPaymentWire>(body, NowPaymentsJson.Options)?.ToDomain();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
