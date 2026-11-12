namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain;

/// <summary>
/// The error codes NOWPayments puts in a failure answer, and the check that lets one into a log line or an exception
/// message. NOWPayments words a code as upper case text with underscores, such as <c>INVALID_API_KEY</c>.
/// </summary>
internal static class NowPaymentsErrorCodes
{
    /// <summary>
    /// The code NOWPayments answers with status 404 when it has no resource with the id asked for: the vendor's generic
    /// not found shape. NOWPayments documents it for subscriptions and subscription plans, and shows no 404 for the
    /// payment read, so taking it there as an unknown payment is an assumption, listed in the README. A 404 of any
    /// other shape is a refusal, and so is this code on any call other than a payment read.
    /// </summary>
    public const string PaymentNotFound = "NOT_FOUND";

    /// <summary>
    /// The longest code kept, in characters.
    /// </summary>
    private const int MaxLength = 64;

    /// <summary>
    /// Keeps a code only when it has the shape of one, so text a server chose freely never reaches a log line or an
    /// exception message.
    /// </summary>
    /// <param name="code">The code as the answer carried it; may be <see langword="null"/>.</param>
    /// <returns>
    /// The code when it is 1 to 64 upper case ASCII letters, digits or underscores, otherwise
    /// <see langword="null"/>.
    /// </returns>
    public static string? Normalize(string? code)
    {
        var shaped = !string.IsNullOrEmpty(code)
            && code.Length <= MaxLength
            && code.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '_');
        return shaped ? code : null;
    }
}
