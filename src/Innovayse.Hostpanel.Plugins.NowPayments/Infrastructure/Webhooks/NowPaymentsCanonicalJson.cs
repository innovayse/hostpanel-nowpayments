using System.Globalization;
using System.Text;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;

/// <summary>
/// Rewrites a notification body into the text NOWPayments signs, written compactly the way JavaScript's
/// <c>JSON.stringify</c> writes it. The signature is over this text, not over the bytes that travelled. NOWPayments'
/// IPN documentation (the "Instant payment notifications" section of its API collection) tells the merchant to sort the
/// parameters and sign <c>JSON.stringify(params, Object.keys(params).sort())</c>; a recursive <c>sortObject</c> variant is
/// also in circulation, and the two differ for nested objects and arrays. Both are implemented, see
/// <see cref="NowPaymentsSigningScheme"/>.
/// </summary>
internal static class NowPaymentsCanonicalJson
{
    /// <summary>The format of the four lower-case hexadecimal digits of a <c>\u</c> escape.</summary>
    private const string EscapeFormat = "x4";

    /// <summary>Rewrites a JSON document by one of the signing schemes.</summary>
    /// <param name="json">The JSON text as received.</param>
    /// <param name="scheme">Which documented scheme to follow.</param>
    /// <returns>The canonical text.</returns>
    /// <exception cref="JsonException">The text is not valid JSON, or holds a number JavaScript could not have written.</exception>
    /// <exception cref="InvalidOperationException">A string in the text cannot be read as text.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scheme"/> is not a defined scheme.</exception>
    public static string Canonicalize(string json, NowPaymentsSigningScheme scheme)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (!Enum.IsDefined(scheme))
        {
            throw new ArgumentOutOfRangeException(nameof(scheme), scheme, "Unknown signing scheme.");
        }

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        // Only the key list scheme has one: the sorted names of the top-level properties, a whitelist for every depth.
        var keyList = scheme == NowPaymentsSigningScheme.TopLevelKeyList && root.ValueKind == JsonValueKind.Object
            ? root.EnumerateObject().Select(property => property.Name).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList()
            : [];

        var builder = new StringBuilder(json.Length);
        Write(builder, root, scheme, keyList);
        return builder.ToString();
    }

    /// <summary>Writes one value.</summary>
    /// <param name="builder">The text so far.</param>
    /// <param name="element">The value to write.</param>
    /// <param name="scheme">The scheme being followed.</param>
    /// <param name="keyList">The whitelist of the key list scheme; empty for the other.</param>
    private static void Write(StringBuilder builder, JsonElement element, NowPaymentsSigningScheme scheme, IReadOnlyList<string> keyList)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                WriteMembers(builder, OrderedMembers(element, scheme, keyList), scheme, keyList);
                break;
            case JsonValueKind.Array when scheme == NowPaymentsSigningScheme.SortedObjects:
                // sortObject rebuilds an array as an object keyed by its indexes, which JavaScript lists in numeric order.
                WriteMembers(
                    builder,
                    element.EnumerateArray().Select((item, index) => (index.ToString(CultureInfo.InvariantCulture), item)).ToList(),
                    scheme,
                    keyList);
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
                    Write(builder, item, scheme, keyList);
                }

                builder.Append(']');
                break;
            case JsonValueKind.String:
                WriteString(builder, element.GetString() ?? string.Empty);
                break;
            case JsonValueKind.Number:
                if (!element.TryGetDouble(out var number) || !double.IsFinite(number))
                {
                    // JavaScript reads 1e999 as Infinity and writes null, so no signer could have signed this text as it stands.
                    throw new JsonException("A number is outside the range JavaScript can write.");
                }

                builder.Append(JavaScriptNumber.Format(number));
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

    /// <summary>Lists the members of an object in the order the scheme writes them; a repeated key keeps its last value, as JavaScript does.</summary>
    /// <param name="element">The object.</param>
    /// <param name="scheme">The scheme being followed.</param>
    /// <param name="keyList">The whitelist of the key list scheme.</param>
    /// <returns>The members to write, in order.</returns>
    private static List<(string Name, JsonElement Value)> OrderedMembers(
        JsonElement element, NowPaymentsSigningScheme scheme, IReadOnlyList<string> keyList)
    {
        var members = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            members[property.Name] = property.Value;
        }

        if (scheme == NowPaymentsSigningScheme.TopLevelKeyList)
        {
            return keyList.Where(members.ContainsKey).Select(name => (name, members[name])).ToList();
        }

        // Integer-like keys come first in numeric order and the rest in the sorted order they were assigned in.
        return members
            .Select(member => (member.Key, member.Value))
            .OrderBy(member => IsArrayIndex(member.Key, out _) ? 0 : 1)
            .ThenBy(member => IsArrayIndex(member.Key, out var index) ? index : 0)
            .ThenBy(member => member.Key, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Writes members as an object, in the order given.</summary>
    /// <param name="builder">The text so far.</param>
    /// <param name="members">The members.</param>
    /// <param name="scheme">The scheme being followed.</param>
    /// <param name="keyList">The whitelist of the key list scheme.</param>
    private static void WriteMembers(
        StringBuilder builder, IReadOnlyList<(string Name, JsonElement Value)> members, NowPaymentsSigningScheme scheme, IReadOnlyList<string> keyList)
    {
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
            Write(builder, value, scheme, keyList);
        }

        builder.Append('}');
    }

    /// <summary>Tells whether a property name is a JavaScript array index: no leading zero and below 2^32 - 1.</summary>
    /// <param name="name">The property name.</param>
    /// <param name="index">The index when it is one.</param>
    /// <returns><see langword="true"/> for a canonical array index.</returns>
    private static bool IsArrayIndex(string name, out uint index)
    {
        index = 0;
        return name.Length > 0
            && (name == "0" || name[0] != '0')
            && name.All(char.IsAsciiDigit)
            && uint.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out index)
            && index != uint.MaxValue;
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
