using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Dtos;

/// <summary>
/// The error body NOWPayments answers a refused call with; only the code is ever read.
/// </summary>
/// <param name="Code">The error code, for example <c>INVALID_API_KEY</c>.</param>
internal sealed record NowPaymentsErrorWire([property: JsonPropertyName("code")] string? Code);
