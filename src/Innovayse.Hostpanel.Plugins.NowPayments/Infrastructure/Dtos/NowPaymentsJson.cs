using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Dtos;

/// <summary>How NOWPayments' JSON is read and written: property names are pinned on the wire records.</summary>
internal static class NowPaymentsJson
{
    /// <summary>The options every wire record is read and written with.</summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
    };
}
