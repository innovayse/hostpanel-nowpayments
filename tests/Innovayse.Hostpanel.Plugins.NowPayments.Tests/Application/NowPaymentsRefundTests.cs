using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Application;

/// <summary>
/// Crypto refunds are manual, so both refund calls refuse and nothing reaches NOWPayments.
/// </summary>
public sealed class NowPaymentsRefundTests
{
    /// <summary>
    /// The refund without a refund id refuses and makes no call.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ByAmount_IsNotSupported()
    {
        var harness = new GatewayHarness();

        var error = await Assert.ThrowsAsync<NotSupportedException>(
            () => harness.Gateway.RefundAsync(NowPaymentsSamples.OrderId, 1050, CancellationToken.None));

        Assert.Contains("manual", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The refusal comes back as a faulted task and is never thrown from the call itself, as the other payment plugins
    /// do, so a caller that awaits later sees the same failure as one that awaits at once.
    /// </summary>
    [Fact]
    public void RefundAsync_ByAmount_ReturnsAFaultedTaskInsteadOfThrowing()
    {
        var harness = new GatewayHarness();

        var task = harness.Gateway.RefundAsync(NowPaymentsSamples.OrderId, 1050, CancellationToken.None);

        Assert.True(task.IsFaulted);
        Assert.IsType<NotSupportedException>(task.Exception!.InnerException);
    }

    /// <summary>
    /// The refund the host calls refuses too, so a host retry can never fake a refund.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ByInstruction_IsNotSupported()
    {
        var harness = new GatewayHarness();
        IPaymentPlugin plugin = harness.Gateway;
        var instruction = new RefundInstruction(NowPaymentsSamples.OrderId, 1050, "refund-1", 0);

        await Assert.ThrowsAsync<NotSupportedException>(() => plugin.RefundAsync(instruction, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }
}
