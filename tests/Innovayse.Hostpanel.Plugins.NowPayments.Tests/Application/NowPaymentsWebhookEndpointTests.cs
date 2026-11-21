using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Configuration;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Application;

/// <summary>
/// The IPN notification as the host delivers it: a callback call with the raw body and the signature header, answered
/// with a plain acknowledgement. A genuine notification is accepted and kept, a forged or unsigned one is refused, a
/// repeat is a no-op, a late report never undoes a newer one, and no notification moves money by itself.
/// </summary>
public sealed class NowPaymentsWebhookEndpointTests
{
    /// <summary>
    /// The key the sample order is kept under.
    /// </summary>
    private const string StoredKey = "nowpayments:payment:INV-1001";

    /// <summary>
    /// A genuine notification is accepted with a plain 200 and kept under the order number.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_GenuineNotification_IsAcceptedAndKept()
    {
        var harness = new GatewayHarness();

        var reply = await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("finished"));

        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal(200, reply.Status);
        Assert.StartsWith("text/plain", reply.ContentType, StringComparison.Ordinal);
        Assert.Equal("OK", TextOf(reply));
        Assert.Contains("finished", harness.Store.Values[StoredKey], StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The header is found whatever the case of its name, and the hex whatever its case.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_SignatureHeaderCaseAndHexCase_DoNotMatter()
    {
        var harness = new GatewayHarness();
        var body = NowPaymentsSamples.Payment("waiting");
        var call = harness.CallWith(body, NowPaymentsSamples.Sign(body, GatewayHarness.IpnSecret).ToUpperInvariant());

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.True(harness.Store.Values.ContainsKey(StoredKey));
    }

    /// <summary>
    /// A notification signed with another secret is refused and nothing is kept.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_ForgedSignature_IsRefused()
    {
        var harness = new GatewayHarness();
        var body = NowPaymentsSamples.Payment("finished");
        var call = harness.CallWith(body, NowPaymentsSamples.Sign(body, "another-secret"));

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Equal("Invalid signature", TextOf(reply));
        Assert.Empty(harness.Store.Values);
        Assert.Equal(0, harness.Store.Writes);
    }

    /// <summary>
    /// A body changed after signing is refused.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_TamperedBody_IsRefused()
    {
        var harness = new GatewayHarness();
        var waiting = NowPaymentsSamples.Payment("waiting");
        var signature = NowPaymentsSamples.Sign(waiting, GatewayHarness.IpnSecret);
        var call = harness.CallWith(NowPaymentsSamples.Payment("finished"), signature);

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Empty(harness.Store.Values);
    }

    /// <summary>
    /// A notification with no signature header, or an empty one, is refused.
    /// </summary>
    /// <param name="signature">The header value, or <see langword="null"/> for no header.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-hex")]
    public async Task HandleAsync_MissingOrJunkSignature_IsRefused(string? signature)
    {
        var harness = new GatewayHarness();
        var call = harness.CallWith(NowPaymentsSamples.Payment("finished"), signature);

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Empty(harness.Store.Values);
    }

    /// <summary>
    /// A body that is not JSON is refused, even with a signature.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_BodyThatIsNotJson_IsRefused()
    {
        var harness = new GatewayHarness();
        var call = harness.CallWith("not json", NowPaymentsSamples.HmacHex("not json", GatewayHarness.IpnSecret));

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(400, reply.Status);
    }

    /// <summary>
    /// With no IPN secret saved nothing can be verified, so every notification is refused.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_NoIpnSecret_IsRefused()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [NowPaymentsConfigKeys.IpnSecret] = null });
        var body = NowPaymentsSamples.Payment("finished");
        var call = harness.CallWith(body, NowPaymentsSamples.Sign(body, "x"));

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Equal("IPN secret is not configured", TextOf(reply));
        Assert.Empty(harness.Store.Values);
    }

    /// <summary>
    /// A call that is not the declared callback route is a 404 problem.
    /// </summary>
    /// <param name="area">The area of the call.</param>
    /// <param name="route">The route of the call.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(PluginArea.Client, "/webhook")]
    [InlineData(PluginArea.Admin, "/webhook")]
    [InlineData(PluginArea.Callback, "/other")]
    public async Task HandleAsync_OtherRoute_IsNotFound(PluginArea area, string route)
    {
        var harness = new GatewayHarness();
        var body = NowPaymentsSamples.Payment("finished");
        var call = harness.CallWith(body, NowPaymentsSamples.Sign(body, GatewayHarness.IpnSecret), area, route);

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal(PluginReplyKind.Problem, reply.Kind);
        Assert.Equal(404, reply.Status);
        Assert.Empty(harness.Store.Values);
    }

    /// <summary>
    /// The same notification delivered twice is acknowledged twice and written once.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_Redelivery_IsAcknowledgedAndWrittenOnce()
    {
        var harness = new GatewayHarness();
        var body = NowPaymentsSamples.Payment("confirming");

        var first = await harness.DeliverSignedAsync(body);
        var second = await harness.DeliverSignedAsync(body);

        Assert.Equal(200, first.Status);
        Assert.Equal(200, second.Status);
        Assert.Equal(1, harness.Store.Writes);
    }

    /// <summary>
    /// A late report of an earlier moment never replaces a newer one.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_LateReport_DoesNotReplaceANewerOne()
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("confirming", NowPaymentsSamples.LaterTime));

        var late = await harness.DeliverSignedAsync(
            NowPaymentsSamples.Payment("waiting", NowPaymentsSamples.EarlierTime));

        Assert.Equal(200, late.Status);
        Assert.Contains("confirming", harness.Store.Values[StoredKey], StringComparison.Ordinal);
        Assert.Equal(1, harness.Store.Writes);
    }

    /// <summary>
    /// Once finished, a later failed or waiting report does not reopen the payment, but a refund does replace it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_AfterFinished_OnlyARefundReplacesIt()
    {
        var harness = new GatewayHarness();
        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("finished"));

        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("failed", NowPaymentsSamples.LaterTime));
        Assert.Contains("finished", harness.Store.Values[StoredKey], StringComparison.Ordinal);

        await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("refunded", NowPaymentsSamples.LaterTime));
        Assert.Contains("refunded", harness.Store.Values[StoredKey], StringComparison.Ordinal);
    }

    /// <summary>
    /// A genuine notification the plugin cannot tie to an order is acknowledged and dropped, so NOWPayments stops
    /// resending it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_GenuineButUnusableBody_IsAcknowledgedAndDropped()
    {
        var harness = new GatewayHarness();

        var reply = await harness.DeliverSignedAsync("{\"payment_status\":\"finished\"}");

        Assert.Equal(200, reply.Status);
        Assert.Equal("OK", TextOf(reply));
        Assert.Empty(harness.Store.Values);
    }

    /// <summary>
    /// A notification for an order number that cannot be a store key is dropped without touching the store.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_OrderNumberOfAnotherShape_IsDropped()
    {
        var harness = new GatewayHarness();

        var reply = await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("finished", orderId: "bad id"));

        Assert.Equal(200, reply.Status);
        Assert.Empty(harness.Store.Values);
    }

    /// <summary>
    /// A rejected notification leaves a warning that holds neither the secret, the signature nor the body.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RejectedNotification_LogsNeitherSecretNorBody()
    {
        var harness = new GatewayHarness();
        var body = NowPaymentsSamples.Payment("finished");
        var signature = NowPaymentsSamples.Sign(body, "another-secret");

        await harness.Gateway.HandleAsync(harness.CallWith(body, signature), CancellationToken.None);

        Assert.NotEmpty(harness.Logger.Entries);
        Assert.All(
            harness.Logger.Entries,
            e =>
            {
                Assert.DoesNotContain(GatewayHarness.IpnSecret, e.Message, StringComparison.Ordinal);
                Assert.DoesNotContain(signature, e.Message, StringComparison.Ordinal);
                Assert.DoesNotContain(NowPaymentsSamples.PaymentId, e.Message, StringComparison.Ordinal);
            });
    }

    /// <summary>
    /// A genuine notification that the full plugin store cannot keep is not acknowledged: the answer is a 503, so
    /// NOWPayments sends it again, an error is logged without the secret or the body, and once the store has room the
    /// repeat is kept.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_StoreFull_AnswersUnavailableAndKeepsTheRepeatWhenThereIsRoom()
    {
        var store = new FakeAdvancedPluginStore { KeyLimit = 0 };
        var harness = new GatewayHarness(store: store);
        var body = NowPaymentsSamples.Payment("finished");

        var refused = await harness.DeliverSignedAsync(body);

        Assert.Equal(503, refused.Status);
        Assert.Equal("Try again later", TextOf(refused));
        Assert.Empty(store.Values);
        Assert.Contains(harness.Logger.Entries, e => e.Level == LogLevel.Error);
        Assert.All(
            harness.Logger.Entries,
            e => Assert.DoesNotContain(GatewayHarness.IpnSecret, e.Message, StringComparison.Ordinal));

        store.KeyLimit = null;
        var repeated = await harness.DeliverSignedAsync(body);

        Assert.Equal(200, repeated.Status);
        Assert.Contains("finished", store.Values[StoredKey], StringComparison.Ordinal);
    }

    /// <summary>
    /// A partly paid notification is acknowledged, kept and logged as a warning that names the order and the payment,
    /// because it never becomes paid on its own and the merchant has to settle it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_PartiallyPaid_IsKeptAndLoggedAsAWarning()
    {
        var harness = new GatewayHarness();

        var reply = await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("partially_paid"));

        Assert.Equal(200, reply.Status);
        Assert.Contains("partially_paid", harness.Store.Values[StoredKey], StringComparison.Ordinal);
        var warning = Assert.Single(harness.Logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains("partly paid", warning.Message, StringComparison.Ordinal);
        Assert.Contains(NowPaymentsSamples.OrderId, warning.Message, StringComparison.Ordinal);
        Assert.Contains(NowPaymentsSamples.PaymentId, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A first report asks the host to read the order once, by the gateway order id the notification carries.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_KeptNotification_AsksTheHostToReadTheOrder()
    {
        var harness = new GatewayHarness();
        var host = new RecordingPaymentHost();

        var reply = await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("finished"), host);

        Assert.Equal(200, reply.Status);
        Assert.Equal(NowPaymentsSamples.OrderId, Assert.Single(host.RequestedOrders));
    }

    /// <summary>
    /// A repeat of a kept report changes nothing, so it asks the host for nothing.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RepeatedNotification_DoesNotAskTheHostAgain()
    {
        var harness = new GatewayHarness();
        var host = new RecordingPaymentHost();
        var body = NowPaymentsSamples.Payment("finished");

        await harness.DeliverSignedAsync(body, host);
        await harness.DeliverSignedAsync(body, host);

        Assert.Single(host.RequestedOrders);
    }

    /// <summary>
    /// A notification the full store cannot keep is refused and asks the host for nothing.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_StoreFull_DoesNotAskTheHost()
    {
        var host = new RecordingPaymentHost();
        var full = new GatewayHarness(store: new FakeAdvancedPluginStore { KeyLimit = 0 });

        var refused = await full.DeliverSignedAsync(NowPaymentsSamples.Payment("finished"), host);

        Assert.Equal(503, refused.Status);
        Assert.Empty(host.RequestedOrders);
    }

    /// <summary>
    /// A notification signed with another secret is refused and asks the host for nothing.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_ForgedNotification_DoesNotAskTheHost()
    {
        var host = new RecordingPaymentHost();
        var harness = new GatewayHarness();
        var body = NowPaymentsSamples.Payment("finished");

        var forged = await harness.Gateway.HandleAsync(
            harness.CallWith(body, NowPaymentsSamples.Sign(body, "another-secret"), host: host),
            CancellationToken.None);

        Assert.Equal(400, forged.Status);
        Assert.Empty(host.RequestedOrders);
    }

    /// <summary>
    /// A host that fails the request does not change the acknowledgement: the payment is already kept, and the failure
    /// is logged as a warning.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_HostRequestFails_StillAcknowledgesAndLogsAWarning()
    {
        var harness = new GatewayHarness();
        var host = new RecordingPaymentHost { Failure = new InvalidOperationException("host is down") };

        var reply = await harness.DeliverSignedAsync(NowPaymentsSamples.Payment("finished"), host);

        Assert.Equal(200, reply.Status);
        Assert.Contains("finished", harness.Store.Values[StoredKey], StringComparison.Ordinal);
        Assert.Contains(harness.Logger.Entries, e => e.Level == LogLevel.Warning);
    }

    /// <summary>
    /// Reads the text of a raw reply.
    /// </summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The body as text.</returns>
    private static string TextOf(PluginReply reply)
    {
        return Encoding.UTF8.GetString(reply.RawBody.Span);
    }
}
