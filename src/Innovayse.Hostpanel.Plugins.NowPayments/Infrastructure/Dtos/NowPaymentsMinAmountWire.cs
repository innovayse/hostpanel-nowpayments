using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Dtos;

/// <summary>
/// The answer of <c>GET /v1/min-amount</c>; only the minimum expressed in the fiat currency asked for is read.
/// </summary>
/// <param name="FiatEquivalent">
/// The smallest payment of the coin, in the fiat currency named by the request, or <see langword="null"/> when
/// NOWPayments gave none.
/// </param>
internal sealed record NowPaymentsMinAmountWire(
    [property: JsonPropertyName("fiat_equivalent")] decimal? FiatEquivalent);
