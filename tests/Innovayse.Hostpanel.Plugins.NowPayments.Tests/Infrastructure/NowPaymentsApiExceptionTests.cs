using Innovayse.Hostpanel.Plugins.NowPayments.Application.Exceptions;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Infrastructure;

/// <summary>
/// The failure of a NOWPayments call: what its message says, what it keeps, and that a kind nobody wrote a message for
/// is refused.
/// </summary>
public sealed class NowPaymentsApiExceptionTests
{
    /// <summary>
    /// One row per failure kind: the operation, the kind, the HTTP status, the error code and the message that must
    /// come out of them.
    /// </summary>
    private static readonly (NowPaymentsOperation, NowPaymentsFailureKind, int, string?, string)[] Cases =
    [
        (NowPaymentsOperation.GetPayment, NowPaymentsFailureKind.Transport, 0, null,
            "NOWPayments GetPayment failed: no usable response."),
        (NowPaymentsOperation.CreateInvoice, NowPaymentsFailureKind.Refused, 400, "AMOUNT_MINIMAL_ERROR",
            "NOWPayments CreateInvoice failed: HTTP 400 AMOUNT_MINIMAL_ERROR."),
        (NowPaymentsOperation.CheckApiKey, NowPaymentsFailureKind.RateLimited, 429, "TOO_MANY_REQUESTS",
            "NOWPayments CheckApiKey failed: rate limited (HTTP 429) TOO_MANY_REQUESTS."),
        (NowPaymentsOperation.CreateInvoice, NowPaymentsFailureKind.ServerError, 503, null,
            "NOWPayments CreateInvoice failed: server error (HTTP 503)."),
        (NowPaymentsOperation.GetPayment, NowPaymentsFailureKind.UnreadableAnswer, 200, null,
            "NOWPayments GetPayment failed: unreadable answer."),
        (NowPaymentsOperation.CreateInvoice, NowPaymentsFailureKind.Redirected, 0, null,
            "NOWPayments CreateInvoice failed: answered from another address."),
        (NowPaymentsOperation.GetPayment, NowPaymentsFailureKind.PaymentNotFound, 404, "NOT_FOUND",
            "NOWPayments GetPayment failed: HTTP 404 NOT_FOUND."),
    ];

    /// <summary>
    /// Every failure kind builds its message from the operation, the reason, the status and the code, and keeps the
    /// operation, the kind, the status and the code for the caller.
    /// </summary>
    [Fact]
    public void Constructor_EveryFailureKind_BuildsItsMessageAndKeepsTheParts()
    {
        foreach (var (operation, kind, status, code, message) in Cases)
        {
            var error = new NowPaymentsApiException(operation, kind, status, code);

            Assert.Equal(message, error.Message);
            Assert.Equal(operation, error.Operation);
            Assert.Equal(kind, error.Kind);
            Assert.Equal(status, error.HttpStatus);
            Assert.Equal(code, error.ErrorCode);
        }
    }

    /// <summary>
    /// Every defined failure kind appears in the table above, so a kind added later without a message row fails here.
    /// </summary>
    [Fact]
    public void Constructor_EveryDefinedKind_IsCoveredByTheTable()
    {
        var covered = Cases.Select(c => c.Item2).ToHashSet();

        Assert.Equal(Enum.GetValues<NowPaymentsFailureKind>().ToHashSet(), covered);
    }

    /// <summary>
    /// The failure has no inner exception, and its text is the type name and the message alone, so nothing a transport
    /// or JSON fault quoted can reach a log through <see cref="object.ToString"/>.
    /// </summary>
    [Fact]
    public void ToString_Failure_HoldsOnlyTheNameAndTheMessage()
    {
        var error = new NowPaymentsApiException(NowPaymentsOperation.GetPayment, NowPaymentsFailureKind.Transport);

        Assert.Null(error.InnerException);
        Assert.Equal(
            "Innovayse.Hostpanel.Plugins.NowPayments.Application.Exceptions.NowPaymentsApiException: "
            + "NOWPayments GetPayment failed: no usable response.",
            error.ToString());
    }

    /// <summary>
    /// A failure kind that is not a defined member has no message and is refused instead of being worded as something
    /// else.
    /// </summary>
    [Fact]
    public void Constructor_FailureKindThatIsNotDefined_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new NowPaymentsApiException(NowPaymentsOperation.GetPayment, (NowPaymentsFailureKind)99));
    }

    /// <summary>
    /// The failure kinds and the operations keep the numbers they were released with, because a value may be stored or
    /// compared by number.
    /// </summary>
    [Fact]
    public void Enums_ExplicitValues_AreStable()
    {
        Assert.Equal(1, (int)NowPaymentsFailureKind.Transport);
        Assert.Equal(2, (int)NowPaymentsFailureKind.Refused);
        Assert.Equal(3, (int)NowPaymentsFailureKind.RateLimited);
        Assert.Equal(4, (int)NowPaymentsFailureKind.ServerError);
        Assert.Equal(5, (int)NowPaymentsFailureKind.UnreadableAnswer);
        Assert.Equal(6, (int)NowPaymentsFailureKind.Redirected);
        Assert.Equal(7, (int)NowPaymentsFailureKind.PaymentNotFound);
        Assert.Equal(1, (int)NowPaymentsOperation.CreateInvoice);
        Assert.Equal(2, (int)NowPaymentsOperation.GetPayment);
        Assert.Equal(3, (int)NowPaymentsOperation.CheckApiKey);
    }
}
