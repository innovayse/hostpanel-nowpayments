using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Application;

/// <summary>Reading the status of a payment from what verified notifications reported, and from NOWPayments for one that is still open.</summary>
public class NowPaymentsGetStatusTests
{
    /// <summary>The path of the sample payment lookup.</summary>
    private static readonly string PaymentPath = "/v1/payment/" + NowPaymentsSamples.PaymentId;

    /// <summary>An order no notification arrived for is pending and asks nothing of NOWPayments.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_NoNotificationYet_IsPending()
    {
        var harness = new GatewayHarness();

        var status = await harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A finished notification makes the order paid, with the invoiced amount, and needs no call to NOWPayments.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_FinishedNotification_IsPaidWithoutACall()
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("finished"));

        var status = await harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(NowPaymentsSamples.PaymentId, status.TransactionId);
        Assert.Equal(1050L, status.AmountMinor);
        Assert.Equal("840", status.Currency);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A partially paid notification is never paid, even though NOWPayments confirms it again.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_PartiallyPaid_IsNeverPaid()
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("partially_paid"));
        harness.Handler.Reply(HttpMethod.Get, PaymentPath, HttpStatusCode.OK, NowPaymentsSamples.Payment("partially_paid"));

        var status = await harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
    }

    /// <summary>An open payment is asked about at NOWPayments, with the API key, and a newer answer is kept.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_OpenPayment_RefreshesFromNowPayments()
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("waiting"));
        harness.Handler.Reply(HttpMethod.Get, PaymentPath, HttpStatusCode.OK, NowPaymentsSamples.Payment("finished", NowPaymentsSamples.LaterTime));

        var status = await harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        var sent = harness.Handler.Requests.Single();
        Assert.Equal(GatewayHarness.ApiKey, sent.Headers["x-api-key"]);
        Assert.Contains("Finished", harness.Store.Values.Single().Value, StringComparison.Ordinal);
    }

    /// <summary>A lookup that answers for another order is ignored.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_LookupOfAnotherOrder_IsIgnored()
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("waiting"));
        harness.Handler.Reply(
            HttpMethod.Get, PaymentPath, HttpStatusCode.OK, NowPaymentsSamples.Payment("finished", NowPaymentsSamples.LaterTime, "OTHER-9"));

        var status = await harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
    }

    /// <summary>A payment that has finished or ended is not asked about again.</summary>
    /// <param name="word">The final status word.</param>
    /// <param name="expected">The state it maps to.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("failed", GatewayPaymentState.Declined)]
    [InlineData("expired", GatewayPaymentState.Declined)]
    [InlineData("refunded", GatewayPaymentState.Declined)]
    public async Task GetStatusAsync_FinalPayment_IsNotAskedAbout(string word, GatewayPaymentState expected)
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment(word));

        var status = await harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None);

        Assert.Equal(expected, status.State);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>An outage while asking about an open payment is raised, so the host asks again.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_OutageOnRefresh_IsRaised()
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("confirming"));
        harness.Handler.Reply(HttpMethod.Get, PaymentPath, HttpStatusCode.BadGateway, "<html>bad gateway</html>");

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None));

        Assert.Equal(502, error.HttpStatus);
        Assert.DoesNotContain("bad gateway", error.Message, StringComparison.Ordinal);
    }

    /// <summary>A gateway order id this plugin could not have created is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_InvalidOrderId_Throws()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.GetStatusAsync("bad id", CancellationToken.None));
    }
}
