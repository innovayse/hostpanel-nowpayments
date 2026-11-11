using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Domain;

/// <summary>Which report of a payment wins, which payments are final, and the stored text.</summary>
public class NowPaymentsPaymentTests
{
    /// <summary>A fixed starting moment.</summary>
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Whether each status is final; a status without an entry fails the test.</summary>
    private static readonly Dictionary<NowPaymentsPaymentStatus, bool> Final = new()
    {
        [NowPaymentsPaymentStatus.Unknown] = false,
        [NowPaymentsPaymentStatus.Waiting] = false,
        [NowPaymentsPaymentStatus.Confirming] = false,
        [NowPaymentsPaymentStatus.Confirmed] = false,
        [NowPaymentsPaymentStatus.Sending] = false,
        [NowPaymentsPaymentStatus.PartiallyPaid] = false,
        [NowPaymentsPaymentStatus.Finished] = true,
        [NowPaymentsPaymentStatus.Failed] = true,
        [NowPaymentsPaymentStatus.Refunded] = true,
        [NowPaymentsPaymentStatus.Expired] = true,
    };

    /// <summary>The word that stands for each status, so a test can build a payment of a given status.</summary>
    private static readonly Dictionary<NowPaymentsPaymentStatus, string> Words = new()
    {
        [NowPaymentsPaymentStatus.Unknown] = "settled",
        [NowPaymentsPaymentStatus.Waiting] = "waiting",
        [NowPaymentsPaymentStatus.Confirming] = "confirming",
        [NowPaymentsPaymentStatus.Confirmed] = "confirmed",
        [NowPaymentsPaymentStatus.Sending] = "sending",
        [NowPaymentsPaymentStatus.PartiallyPaid] = "partially_paid",
        [NowPaymentsPaymentStatus.Finished] = "finished",
        [NowPaymentsPaymentStatus.Failed] = "failed",
        [NowPaymentsPaymentStatus.Refunded] = "refunded",
        [NowPaymentsPaymentStatus.Expired] = "expired",
    };

    /// <summary>Builds a payment of the sample order at a moment after <see cref="T0"/>.</summary>
    /// <param name="word">The status word.</param>
    /// <param name="minutes">Minutes after <see cref="T0"/>.</param>
    /// <returns>The payment.</returns>
    private static NowPaymentsPayment Make(string word, int minutes = 0)
    {
        return new NowPaymentsPayment("INV-1", "42", word, 10.5m, "USD", T0.AddMinutes(minutes));
    }

    /// <summary>The first report is always kept.</summary>
    [Fact]
    public void Supersedes_NothingKept_IsTrue()
    {
        Assert.True(Make("waiting").Supersedes(null));
    }

    /// <summary>A newer report replaces an older one, and an older report never replaces a newer one.</summary>
    [Fact]
    public void Supersedes_OrdersReportsByTheirUpdateTime()
    {
        Assert.True(Make("confirming", 5).Supersedes(Make("waiting")));
        Assert.False(Make("waiting").Supersedes(Make("confirming", 5)));
    }

    /// <summary>A finished payment is replaced only by a refund, never by a later open status.</summary>
    [Fact]
    public void Supersedes_FinishedIsReplacedOnlyByARefund()
    {
        var finished = Make("finished");

        Assert.False(Make("waiting", 10).Supersedes(finished));
        Assert.False(Make("failed", 10).Supersedes(finished));
        Assert.True(Make("refunded", 10).Supersedes(finished));
        Assert.False(Make("refunded", -10).Supersedes(finished));
    }

    /// <summary>Only finished, failed, refunded and expired payments are final, and every status member has an expectation.</summary>
    [Fact]
    public void IsFinal_FollowsTheStatus()
    {
        foreach (var status in Enum.GetValues<NowPaymentsPaymentStatus>())
        {
            Assert.True(Final.ContainsKey(status), $"The status {status} has no expectation.");
            Assert.True(Words.ContainsKey(status), $"The status {status} has no word.");
            Assert.Equal(Final[status], Make(Words[status]).IsFinal);
        }
    }

    /// <summary>A payment survives the trip through the stored text, with and without an amount, and keeps NOWPayments' own word.</summary>
    [Fact]
    public void StoredText_RoundTrips()
    {
        var full = Make("partially_paid", 3);
        var bare = new NowPaymentsPayment("INV-2", "7", "settled", null, null, T0);

        Assert.Equal(full, NowPaymentsPayment.FromStoredText(full.ToStoredText()));
        Assert.Equal(bare, NowPaymentsPayment.FromStoredText(bare.ToStoredText()));
        Assert.Equal("settled", NowPaymentsPayment.FromStoredText(bare.ToStoredText())!.RawStatus);
    }

    /// <summary>Text that is missing or not in the stored form reads as nothing.</summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a;b;c")]
    [InlineData("INV;1;Waiting;1;USD;2026-01-01T12:00:00.0000000+00:00")]
    [InlineData("INV;1;waiting;notanumber;USD;2026-01-01T12:00:00.0000000+00:00")]
    [InlineData("INV;1;waiting;1;USD;notatime")]
    public void FromStoredText_Garbage_IsNull(string? text)
    {
        Assert.Null(NowPaymentsPayment.FromStoredText(text));
    }

    /// <summary>A status word is 1 to 32 lower-case letters and underscores.</summary>
    [Fact]
    public void IsStatusWord_AcceptsOnlyLowerCaseWords()
    {
        Assert.True(NowPaymentsPayment.IsStatusWord("partially_paid"));
        Assert.False(NowPaymentsPayment.IsStatusWord(null));
        Assert.False(NowPaymentsPayment.IsStatusWord(string.Empty));
        Assert.False(NowPaymentsPayment.IsStatusWord("Finished"));
        Assert.False(NowPaymentsPayment.IsStatusWord("a;b"));
        Assert.False(NowPaymentsPayment.IsStatusWord(new string('a', 33)));
    }
}
