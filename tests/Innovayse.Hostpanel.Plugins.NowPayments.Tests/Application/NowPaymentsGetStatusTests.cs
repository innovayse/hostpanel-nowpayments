using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Exceptions;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Application;

/// <summary>
/// Reading the status of a payment from what verified notifications reported, and from NOWPayments for one that is
/// still open.
/// </summary>
public sealed class NowPaymentsGetStatusTests
{
    /// <summary>
    /// The path of the sample payment lookup.
    /// </summary>
    private static readonly string PaymentPath = "/v1/payment/" + NowPaymentsSamples.PaymentId;

    /// <summary>
    /// An order no notification arrived for is pending and asks nothing of NOWPayments.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_NoNotificationYet_IsPending()
    {
        var harness = new GatewayHarness();

        var status = await harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A finished notification makes the order paid, with the invoiced amount, and needs no call to NOWPayments.
    /// </summary>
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

    /// <summary>
    /// A partially paid notification is never paid, even though NOWPayments confirms it again.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_PartiallyPaid_IsNeverPaid()
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("partially_paid"));
        harness.Handler.Reply(
            HttpMethod.Get, PaymentPath, HttpStatusCode.OK, NowPaymentsSamples.Payment("partially_paid"));

        var status = await harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
    }

    /// <summary>
    /// An open payment is asked about at NOWPayments, with the API key, and a newer answer is kept.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_OpenPayment_RefreshesFromNowPayments()
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("waiting"));
        harness.Handler.Reply(
            HttpMethod.Get,
            PaymentPath,
            HttpStatusCode.OK,
            NowPaymentsSamples.Payment("finished", NowPaymentsSamples.LaterTime));

        var status = await harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        var sent = harness.Handler.Requests.Single();
        Assert.Equal(GatewayHarness.ApiKey, sent.Headers["x-api-key"]);
        Assert.Contains("finished", harness.Store.Values.Single().Value, StringComparison.Ordinal);
    }

    /// <summary>
    /// A lookup that answers for another order is ignored.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_LookupOfAnotherOrder_IsIgnored()
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("waiting"));
        harness.Handler.Reply(
            HttpMethod.Get,
            PaymentPath,
            HttpStatusCode.OK,
            NowPaymentsSamples.Payment("finished", NowPaymentsSamples.LaterTime, "OTHER-9"));

        var status = await harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
    }

    /// <summary>
    /// A payment that has finished or ended is not asked about again.
    /// </summary>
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

    /// <summary>
    /// An outage while asking about an open payment is raised, so the host asks again.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_OutageOnRefresh_IsRaised()
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("confirming"));
        harness.Handler.Reply(HttpMethod.Get, PaymentPath, HttpStatusCode.BadGateway, "<html>bad gateway</html>");

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None));

        Assert.Equal(NowPaymentsFailureKind.ServerError, error.Kind);
        Assert.DoesNotContain("bad gateway", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A payment id NOWPayments explicitly does not know is gone for good, so the order is declined.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_UnknownPaymentId_IsDeclined()
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("waiting"));
        harness.Handler.Reply(
            HttpMethod.Get, PaymentPath, HttpStatusCode.NotFound, NowPaymentsSamples.Error("NOT_FOUND"));

        var status = await harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Null(status.TransactionId);
        Assert.Equal("not-found", status.RawStatus);
    }

    /// <summary>
    /// A bare 404 without the not-found code, such as a wrong path or a proxy page, is raised and never read as a
    /// decline.
    /// </summary>
    /// <param name="body">The 404 body.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("<html>not found</html>")]
    [InlineData("{}")]
    [InlineData("{\"status\":false,\"code\":\"ROUTE_NOT_FOUND\"}")]
    public async Task GetStatusAsync_BareNotFound_IsRaisedNotDeclined(string body)
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("waiting"));
        harness.Handler.Reply(HttpMethod.Get, PaymentPath, HttpStatusCode.NotFound, body);

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None));

        Assert.Equal(NowPaymentsFailureKind.Refused, error.Kind);
    }

    /// <summary>
    /// A rate limit, a server error or a refused key is raised, never read as a decline.
    /// </summary>
    /// <param name="httpStatus">The status NOWPayments answers.</param>
    /// <param name="kind">The name of the failure kind it must give.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(429, "RateLimited")]
    [InlineData(500, "ServerError")]
    [InlineData(503, "ServerError")]
    [InlineData(403, "Refused")]
    public async Task GetStatusAsync_OtherFailures_AreRaised(int httpStatus, string kind)
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("waiting"));
        harness.Handler.Reply(HttpMethod.Get, PaymentPath, (HttpStatusCode)httpStatus, "{}");

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(
            () => harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None));

        Assert.Equal(Enum.Parse<NowPaymentsFailureKind>(kind), error.Kind);
        Assert.Equal(httpStatus, error.HttpStatus);
    }

    /// <summary>
    /// A lookup that gets no answer for thirty seconds on the gateway's clock is raised as a transport failure, so the
    /// host asks again.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_NoAnswerOnRefresh_IsRaisedAsATransportFailure()
    {
        var time = new FakeTimeProvider();
        var harness = new GatewayHarness(time: time);
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("waiting"));
        harness.Handler.Stall(HttpMethod.Get, PaymentPath);
        var pending = harness.Gateway.GetStatusAsync(NowPaymentsSamples.OrderId, CancellationToken.None);

        time.Advance(TimeSpan.FromSeconds(30));

        var error = await Assert.ThrowsAsync<NowPaymentsApiException>(() => pending);
        Assert.Equal(NowPaymentsFailureKind.Transport, error.Kind);
    }

    /// <summary>
    /// A gateway order id this plugin could not have created is refused.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_InvalidOrderId_Throws()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.GetStatusAsync("bad id", CancellationToken.None));
    }
}
