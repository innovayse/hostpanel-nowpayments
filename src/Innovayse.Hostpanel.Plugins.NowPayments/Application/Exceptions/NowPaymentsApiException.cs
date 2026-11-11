namespace Innovayse.Hostpanel.Plugins.NowPayments.Application.Exceptions;

/// <summary>
/// A call to NOWPayments failed: it refused the call, answered with something unreadable, or did not answer. The message
/// names the operation, the HTTP status and NOWPayments' error code, and nothing else: no response body, no API key and no
/// payer data.
/// </summary>
public sealed class NowPaymentsApiException : Exception
{
    /// <summary>The <see cref="HttpStatus"/> of a failure that produced no HTTP status (a timeout or a broken connection).</summary>
    public const int TransportFailure = 0;

    /// <summary>The <see cref="HttpStatus"/> of a failure where NOWPayments answered with success but with something the plugin cannot use.</summary>
    public const int UnusableResponse = -1;

    /// <summary>Initializes the exception.</summary>
    /// <param name="operation">What was being done, for example <c>create invoice</c>.</param>
    /// <param name="httpStatus">The HTTP status, <see cref="TransportFailure"/> or <see cref="UnusableResponse"/>.</param>
    /// <param name="errorCode">NOWPayments' error code, or <see langword="null"/> when it gave none.</param>
    /// <param name="innerException">The exception that caused the failure, if any.</param>
    public NowPaymentsApiException(string operation, int httpStatus, string? errorCode, Exception? innerException = null)
        : base(BuildMessage(operation, httpStatus, errorCode), innerException)
    {
        Operation = operation;
        HttpStatus = httpStatus;
        ErrorCode = errorCode;
    }

    /// <summary>Gets what was being done when the call failed.</summary>
    public string Operation { get; }

    /// <summary>Gets the HTTP status, <see cref="TransportFailure"/> when there was none, or <see cref="UnusableResponse"/>.</summary>
    public int HttpStatus { get; }

    /// <summary>Gets NOWPayments' error code (for example <c>INVALID_API_KEY</c>), or <see langword="null"/>.</summary>
    public string? ErrorCode { get; }

    /// <summary>Builds the message from the parts that are safe to show.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="httpStatus">The HTTP status, <see cref="TransportFailure"/> or <see cref="UnusableResponse"/>.</param>
    /// <param name="errorCode">NOWPayments' error code, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static string BuildMessage(string operation, int httpStatus, string? errorCode)
    {
        var status = httpStatus switch
        {
            TransportFailure => "no response",
            UnusableResponse => "an unusable response",
            _ => $"HTTP {httpStatus}",
        };
        var code = string.IsNullOrEmpty(errorCode) ? string.Empty : $" {errorCode}";
        return $"NOWPayments {operation} failed: {status}{code}.";
    }
}
