using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Dtos;

/// <summary>
/// Reads an identifier NOWPayments writes sometimes as a JSON string and sometimes as a JSON number (payment ids and
/// invoice ids) into a string, so the plugin handles one shape.
/// </summary>
internal sealed class NowPaymentsFlexibleStringConverter : JsonConverter<string>
{
    /// <inheritdoc/>
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString(),
            JsonTokenType.Number => Encoding.UTF8.GetString(reader.ValueSpan),
            _ => throw new JsonException("An identifier must be a string or a number."),
        };
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value);
    }
}
