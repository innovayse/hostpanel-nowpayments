using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;

/// <summary>
/// Writes a number the way JavaScript's <c>JSON.stringify</c> does. NOWPayments signs the text <c>JSON.stringify</c>
/// makes of the notification, so the plugin must produce the same digits for a number or the signature of a valid
/// notification would not match.
/// </summary>
internal static class JavaScriptNumber
{
    /// <summary>
    /// The largest decimal exponent JavaScript still writes without an exponent part.
    /// </summary>
    private const int MaxPlainExponent = 21;

    /// <summary>
    /// The smallest decimal exponent (exclusive) JavaScript still writes as a plain fraction.
    /// </summary>
    private const int MinPlainExponent = -6;

    /// <summary>
    /// Formats a finite number by the rules of ECMAScript <c>Number::toString</c>.
    /// </summary>
    /// <param name="value">The number; must be finite.</param>
    /// <returns>The text: <c>5</c> for 5.0, <c>1e-7</c> for 0.0000001, <c>1e+21</c> for 1e21.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is not finite.</exception>
    public static string Format(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Only a finite number can be written.");
        }

        if (value == 0)
        {
            return "0";
        }

        // "R" gives the shortest digits that read back to the same double, which is what JavaScript prints too; only
        // the layout around those digits differs, so it is rebuilt below.
        var text = Math.Abs(value).ToString("R", CultureInfo.InvariantCulture);
        var exponentAt = text.IndexOf('E', StringComparison.Ordinal);
        var exponent = exponentAt < 0 ? 0 : int.Parse(text[(exponentAt + 1)..], CultureInfo.InvariantCulture);
        var mantissa = exponentAt < 0 ? text : text[..exponentAt];
        var dotAt = mantissa.IndexOf('.', StringComparison.Ordinal);
        var integerPart = dotAt < 0 ? mantissa : mantissa[..dotAt];
        var fraction = dotAt < 0 ? string.Empty : mantissa[(dotAt + 1)..];

        // The value is 0.<digits> times ten to the power point.
        var all = integerPart + fraction;
        var point = integerPart.Length + exponent;
        var trimmed = all.TrimStart('0');
        point -= all.Length - trimmed.Length;
        var digits = trimmed.TrimEnd('0');

        var body = Layout(digits, point);
        return value < 0 ? "-" + body : body;
    }

    /// <summary>
    /// Lays digits out around the decimal point as JavaScript does.
    /// </summary>
    /// <param name="digits">The significant digits, without leading or trailing zeros.</param>
    /// <param name="point">Where the decimal point sits: the value is 0.digits times ten to the power of this.</param>
    /// <returns>The text of the absolute value.</returns>
    private static string Layout(string digits, int point)
    {
        var count = digits.Length;
        if (count <= point && point <= MaxPlainExponent)
        {
            return digits + new string('0', point - count);
        }

        if (point > 0 && point <= MaxPlainExponent)
        {
            return digits[..point] + "." + digits[point..];
        }

        if (point > MinPlainExponent && point <= 0)
        {
            return "0." + new string('0', -point) + digits;
        }

        var exponent = point - 1;
        var sign = exponent < 0 ? '-' : '+';
        var suffix = "e" + sign + Math.Abs(exponent).ToString(CultureInfo.InvariantCulture);
        return count == 1 ? digits + suffix : digits[..1] + "." + digits[1..] + suffix;
    }
}
