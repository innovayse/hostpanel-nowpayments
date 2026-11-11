using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;

/// <summary>
/// Rewrites a notification body into the text NOWPayments signs: the JSON with the keys of every object sorted, written
/// compactly the way JavaScript's <c>JSON.stringify</c> writes it. The signature is over this text, not over the bytes that
/// travelled.
/// </summary>
internal static class NowPaymentsCanonicalJson
{
    /// <summary>The format of the four lower-case hexadecimal digits of a <c>\u</c> escape.</summary>
    private const string EscapeFormat = "x4";

    /// <summary>Rewrites a JSON document: object keys sorted by UTF-16 code unit at every depth, array order kept, no spacing.</summary>
    /// <param name="json">The JSON text as received.</param>
    /// <returns>The canonical text.</returns>
    /// <exception cref="JsonException">The text is not valid JSON.</exception>
    /// <exception cref="InvalidOperationException">A string in the text cannot be read as text.</exception>
    public static string Canonicalize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        var builder = new StringBuilder(json.Length);
        Write(builder, document.RootElement);
        return builder.ToString();
    }

    /// <summary>Writes one value.</summary>
    /// <param name="builder">The text so far.</param>
    /// <param name="element">The value to write.</param>
    private static void Write(StringBuilder builder, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                WriteObject(builder, element);
                break;
            case JsonValueKind.Array:
                builder.Append('[');
                var first = true;
                foreach (var item in element.EnumerateArray())
                {
                    if (!first)
                    {
                        builder.Append(',');
                    }

                    first = false;
                    Write(builder, item);
                }

                builder.Append(']');
                break;
            case JsonValueKind.String:
                WriteString(builder, element.GetString()!);
                break;
            case JsonValueKind.Number:
                builder.Append(JavaScriptNumber.Format(element.GetDouble()));
                break;
            case JsonValueKind.True:
                builder.Append("true");
                break;
            case JsonValueKind.False:
                builder.Append("false");
                break;
            default:
                builder.Append("null");
                break;
        }
    }

    /// <summary>Writes an object with its keys sorted; a repeated key keeps its last value, as JavaScript does.</summary>
    /// <param name="builder">The text so far.</param>
    /// <param name="element">The object.</param>
    private static void WriteObject(StringBuilder builder, JsonElement element)
    {
        var members = new SortedDictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            members[property.Name] = property.Value;
        }

        builder.Append('{');
        var first = true;
        foreach (var (name, value) in members)
        {
            if (!first)
            {
                builder.Append(',');
            }

            first = false;
            WriteString(builder, name);
            builder.Append(':');
            Write(builder, value);
        }

        builder.Append('}');
    }

    /// <summary>
    /// Writes a string as <c>JSON.stringify</c> does: only the quote, the backslash and the control characters are escaped
    /// (short forms where JavaScript has them, lower-case <c>\u00xx</c> otherwise), and every other character is written as
    /// it is, non-ASCII ones included.
    /// </summary>
    /// <param name="builder">The text so far.</param>
    /// <param name="value">The string.</param>
    private static void WriteString(StringBuilder builder, string value)
    {
        builder.Append('"');
        foreach (var c in value)
        {
            switch (c)
            {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '\b':
                    builder.Append("\\b");
                    break;
                case '\f':
                    builder.Append("\\f");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                default:
                    if (c < ' ')
                    {
                        builder.Append("\\u").Append(((int)c).ToString(EscapeFormat, CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        builder.Append(c);
                    }

                    break;
            }
        }

        builder.Append('"');
    }
}
