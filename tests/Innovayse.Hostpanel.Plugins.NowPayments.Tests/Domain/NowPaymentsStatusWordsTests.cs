using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Domain;

/// <summary>
/// Reading NOWPayments' status words: the nine documented lower-case words and nothing else.
/// </summary>
public sealed class NowPaymentsStatusWordsTests
{
    /// <summary>
    /// The word NOWPayments writes for every status except the unknown one; a status without an entry fails the test.
    /// </summary>
    private static readonly Dictionary<NowPaymentsPaymentStatus, string> Words = new()
    {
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

    /// <summary>
    /// Every status member but the unknown one has a word, and that word reads back into the member.
    /// </summary>
    [Fact]
    public void ParseStatus_EveryStatusRoundTripsThroughItsWord()
    {
        var known = Enum.GetValues<NowPaymentsPaymentStatus>().Where(s => s != NowPaymentsPaymentStatus.Unknown);
        foreach (var status in known)
        {
            Assert.True(Words.ContainsKey(status), $"The status {status} has no expected word.");
            Assert.Equal(status, NowPaymentsStatusWords.ParseStatus(Words[status]));
        }
    }

    /// <summary>
    /// A word that is empty, missing, numeric, spelled another way, in another case or invented reads as unknown.
    /// </summary>
    /// <param name="word">The word.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("7")]
    [InlineData("_")]
    [InlineData("settled")]
    [InlineData("Finished")]
    [InlineData("FINISHED")]
    [InlineData("partiallypaid")]
    [InlineData("partially-paid")]
    [InlineData(" finished")]
    public void ParseStatus_AnythingElse_ReadsUnknown(string? word)
    {
        Assert.Equal(NowPaymentsPaymentStatus.Unknown, NowPaymentsStatusWords.ParseStatus(word));
    }
}
