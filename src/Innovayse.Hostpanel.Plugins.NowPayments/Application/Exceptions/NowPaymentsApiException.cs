using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Application.Exceptions;

/// <summary>
/// A call to NOWPayments failed: it refused the call, answered with something unreadable or from another address, did
/// not know the payment or did not answer. The message names the operation, the kind of failure, the HTTP status and
/// NOWPayments' error code, and nothing else: no response body, no API key and no payer data. It keeps no inner
/// exception either, because the text of a transport or JSON fault can quote the address or the body; the kind says
/// what failed.
/// </summary>
internal sealed class NowPaymentsApiException : Exception
{
    /// <summary>
    /// Initializes the exception.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="httpStatus">The HTTP status, or zero when there was none.</param>
    /// <param name="errorCode">
    /// NOWPayments' error code, or <see langword="null"/> when it gave none or an unusable one.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined member.</exception>
    public NowPaymentsApiException(
        NowPaymentsOperation operation, NowPaymentsFailureKind kind, int httpStatus = 0, string? errorCode = null)
        : base(BuildMessage(operation, kind, httpStatus, errorCode))
    {
        Operation = operation;
        Kind = kind;
        HttpStatus = httpStatus;
        ErrorCode = errorCode;
    }

    /// <summary>
    /// Gets what was being done when the call failed.
    /// </summary>
    public NowPaymentsOperation Operation { get; }

    /// <summary>
    /// Gets why the call failed.
    /// </summary>
    public NowPaymentsFailureKind Kind { get; }

    /// <summary>
    /// Gets the HTTP status, or zero when there was none.
    /// </summary>
    public int HttpStatus { get; }

    /// <summary>
    /// Gets NOWPayments' error code (for example <c>INVALID_API_KEY</c>), or <see langword="null"/>.
    /// </summary>
    public string? ErrorCode { get; }

    /// <summary>
    /// Builds the message from the parts that are safe to show.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="httpStatus">The HTTP status, or zero.</param>
    /// <param name="errorCode">NOWPayments' error code, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined member.</exception>
    private static string BuildMessage(
        NowPaymentsOperation operation, NowPaymentsFailureKind kind, int httpStatus, string? errorCode)
    {
        var reason = kind switch
        {
            NowPaymentsFailureKind.Transport => "no usable response",
            NowPaymentsFailureKind.Refused or NowPaymentsFailureKind.PaymentNotFound => $"HTTP {httpStatus}",
            NowPaymentsFailureKind.RateLimited => $"rate limited (HTTP {httpStatus})",
            NowPaymentsFailureKind.ServerError => $"server error (HTTP {httpStatus})",
            NowPaymentsFailureKind.UnreadableAnswer => "unreadable answer",
            NowPaymentsFailureKind.Redirected => "answered from another address",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The failure kind has no message."),
        };
        var code = string.IsNullOrEmpty(errorCode) ? string.Empty : $" {errorCode}";
        return $"NOWPayments {operation} failed: {reason}{code}.";
    }
}
