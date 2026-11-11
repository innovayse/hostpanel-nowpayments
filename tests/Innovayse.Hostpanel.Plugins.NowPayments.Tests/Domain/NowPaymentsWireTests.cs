using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Domain;

/// <summary>Reading NOWPayments' status words: all nine known words, and nothing unknown can look like success.</summary>
public class NowPaymentsWireTests
{
    /// <summary>Each documented status word reads into its member.</summary>
    /// <param name="word">The word as NOWPayments writes it.</param>
    /// <param name="expected">The member it names.</param>
    [Theory]
    [InlineData("waiting", NowPaymentsPaymentStatus.Waiting)]
    [InlineData("confirming", NowPaymentsPaymentStatus.Confirming)]
    [InlineData("confirmed", NowPaymentsPaymentStatus.Confirmed)]
    [InlineData("sending", NowPaymentsPaymentStatus.Sending)]
    [InlineData("partially_paid", NowPaymentsPaymentStatus.PartiallyPaid)]
    [InlineData("finished", NowPaymentsPaymentStatus.Finished)]
    [InlineData("failed", NowPaymentsPaymentStatus.Failed)]
    [InlineData("refunded", NowPaymentsPaymentStatus.Refunded)]
    [InlineData("expired", NowPaymentsPaymentStatus.Expired)]
    public void Parse_KnownWord_ReadsTheMember(string word, NowPaymentsPaymentStatus expected)
    {
        Assert.Equal(expected, NowPaymentsWire.Parse(word, NowPaymentsPaymentStatus.Unknown));
    }

    /// <summary>An empty, numeric, missing or invented word reads as unknown.</summary>
    /// <param name="word">The word.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("7")]
    [InlineData("_")]
    [InlineData("settled")]
    public void Parse_UnknownWord_ReadsUnknown(string? word)
    {
        Assert.Equal(NowPaymentsPaymentStatus.Unknown, NowPaymentsWire.Parse(word, NowPaymentsPaymentStatus.Unknown));
    }
}
