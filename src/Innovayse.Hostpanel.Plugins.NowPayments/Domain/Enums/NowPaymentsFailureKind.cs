namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

/// <summary>
/// Why a call to NOWPayments failed, so a caller can tell an unknown payment from a refusal, a limit, a fault of the
/// server, an outage, an unreadable answer and an answer from somewhere else. Values start at 1.
/// </summary>
internal enum NowPaymentsFailureKind
{
    /// <summary>
    /// The call got no usable response: a timeout, a broken connection or a body that stopped mid read.
    /// </summary>
    Transport = 1,

    /// <summary>
    /// NOWPayments answered with a failure status other than a limit or a fault of the server.
    /// </summary>
    Refused = 2,

    /// <summary>
    /// NOWPayments answered that too many calls were made (HTTP 429), so the same call can succeed later.
    /// </summary>
    RateLimited = 3,

    /// <summary>
    /// NOWPayments answered with a fault of its own (HTTP 500 or above), so the same call can succeed later.
    /// </summary>
    ServerError = 4,

    /// <summary>
    /// The answer is not what the call promises: not the JSON of the expected record, or longer than the plugin reads.
    /// </summary>
    UnreadableAnswer = 5,

    /// <summary>
    /// The answer came from another address than the one called, because the request was redirected, so it is not
    /// read.
    /// </summary>
    Redirected = 6,

    /// <summary>
    /// NOWPayments answered that it does not know the payment, so the call can never succeed as asked.
    /// </summary>
    PaymentNotFound = 7,
}
