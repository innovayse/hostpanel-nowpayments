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
    [InlineData("waiting", "Waiting")]
    [InlineData("confirming", "Confirming")]
    [InlineData("confirmed", "Confirmed")]
    [InlineData("sending", "Sending")]
    [InlineData("partially_paid", "PartiallyPaid")]
    [InlineData("finished", "Finished")]
    [InlineData("failed", "Failed")]
    [InlineData("refunded", "Refunded")]
    [InlineData("expired", "Expired")]
    public void Parse_KnownWord_ReadsTheMember(string word, string expected)
    {
        Assert.Equal(Enum.Parse<NowPaymentsPaymentStatus>(expected), NowPaymentsWire.Parse(word, NowPaymentsPaymentStatus.Unknown));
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
