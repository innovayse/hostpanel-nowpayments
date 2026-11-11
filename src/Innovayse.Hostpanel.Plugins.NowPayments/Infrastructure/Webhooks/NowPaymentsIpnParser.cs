using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;

/// <summary>Reads the payment out of an IPN notification body that has already been verified.</summary>
internal sealed class NowPaymentsIpnParser : INowPaymentsIpnParser
{
    /// <inheritdoc/>
    public NowPaymentsPayment? Parse(string body)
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
