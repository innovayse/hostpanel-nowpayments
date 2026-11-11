using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Domain;

/// <summary>Which report of a payment wins, which payments are final, and the stored text.</summary>
public class NowPaymentsPaymentTests
{
    /// <summary>A fixed starting moment.</summary>
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Builds a payment of the sample order at a moment after <see cref="T0"/>.</summary>
    /// <param name="status">The status.</param>
    /// <param name="minutes">Minutes after <see cref="T0"/>.</param>
    /// <returns>The payment.</returns>
    private static NowPaymentsPayment Make(NowPaymentsPaymentStatus status, int minutes = 0)
    {
        return new NowPaymentsPayment("INV-1", "42", status, 10.5m, "USD", T0.AddMinutes(minutes));
    }

    /// <summary>The first report is always kept.</summary>
    [Fact]
    public void Supersedes_NothingKept_IsTrue()
    {
        Assert.True(Make(NowPaymentsPaymentStatus.Waiting).Supersedes(null));
    }

    /// <summary>A newer report replaces an older one, and an older report never replaces a newer one.</summary>
    [Fact]
    public void Supersedes_OrdersReportsByTheirUpdateTime()
    {
        Assert.True(Make(NowPaymentsPaymentStatus.Confirming, 5).Supersedes(Make(NowPaymentsPaymentStatus.Waiting)));
        Assert.False(Make(NowPaymentsPaymentStatus.Waiting).Supersedes(Make(NowPaymentsPaymentStatus.Confirming, 5)));
    }

    /// <summary>A finished payment is replaced only by a refund, never by a later open status.</summary>
    [Fact]
    public void Supersedes_FinishedIsReplacedOnlyByARefund()
    {
        var finished = Make(NowPaymentsPaymentStatus.Finished);

        Assert.False(Make(NowPaymentsPaymentStatus.Waiting, 10).Supersedes(finished));
        Assert.False(Make(NowPaymentsPaymentStatus.Failed, 10).Supersedes(finished));
        Assert.True(Make(NowPaymentsPaymentStatus.Refunded, 10).Supersedes(finished));
        Assert.False(Make(NowPaymentsPaymentStatus.Refunded, -10).Supersedes(finished));
    }

    /// <summary>Only finished, failed, refunded and expired payments are final.</summary>
    /// <param name="status">The status.</param>
    /// <param name="expected">Whether it is final.</param>
    [Theory]
    [InlineData(NowPaymentsPaymentStatus.Waiting, false)]
    [InlineData(NowPaymentsPaymentStatus.Confirming, false)]
    [InlineData(NowPaymentsPaymentStatus.Confirmed, false)]
    [InlineData(NowPaymentsPaymentStatus.Sending, false)]
    [InlineData(NowPaymentsPaymentStatus.PartiallyPaid, false)]
    [InlineData(NowPaymentsPaymentStatus.Unknown, false)]
    [InlineData(NowPaymentsPaymentStatus.Finished, true)]
    [InlineData(NowPaymentsPaymentStatus.Failed, true)]
    [InlineData(NowPaymentsPaymentStatus.Refunded, true)]
    [InlineData(NowPaymentsPaymentStatus.Expired, true)]
    public void IsFinal_FollowsTheStatus(NowPaymentsPaymentStatus status, bool expected)
    {
        Assert.Equal(expected, Make(status).IsFinal);
    }

    /// <summary>A payment survives the trip through the stored text, with and without an amount.</summary>
    [Fact]
    public void StoredText_RoundTrips()
    {
        var full = Make(NowPaymentsPaymentStatus.PartiallyPaid, 3);
        var bare = new NowPaymentsPayment("INV-2", "7", NowPaymentsPaymentStatus.Waiting, null, null, T0);

        Assert.Equal(full, NowPaymentsPayment.FromStoredText(full.ToStoredText()));
        Assert.Equal(bare, NowPaymentsPayment.FromStoredText(bare.ToStoredText()));
    }

    /// <summary>Text that is missing or not in the stored form reads as nothing.</summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a;b;c")]
    [InlineData("INV;1;NoSuchStatus;1;USD;2026-01-01T12:00:00.0000000+00:00")]
    [InlineData("INV;1;Waiting;notanumber;USD;2026-01-01T12:00:00.0000000+00:00")]
    [InlineData("INV;1;Waiting;1;USD;notatime")]
    public void FromStoredText_Garbage_IsNull(string? text)
    {
        Assert.Null(NowPaymentsPayment.FromStoredText(text));
    }
}
