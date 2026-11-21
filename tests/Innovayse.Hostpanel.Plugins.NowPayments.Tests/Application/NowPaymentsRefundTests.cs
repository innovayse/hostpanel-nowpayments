using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Application;

/// <summary>
/// Crypto refunds are manual, so the refund call refuses and nothing reaches NOWPayments.
/// </summary>
public sealed class NowPaymentsRefundTests
{
    /// <summary>
    /// The refund the host calls refuses, so a host retry can never fake a refund, and makes no call.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ByInstruction_IsNotSupported()
    {
        var harness = new GatewayHarness();
        var instruction = new RefundInstruction(NowPaymentsSamples.OrderId, 1050, "refund-1", 0);

        var error = await Assert.ThrowsAsync<NotSupportedException>(
            () => harness.Gateway.RefundAsync(instruction, CancellationToken.None));

        Assert.Contains("manual", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The refusal comes back as a faulted task and is never thrown from the call itself, as the other payment plugins
    /// do, so a caller that awaits later sees the same failure as one that awaits at once.
    /// </summary>
    [Fact]
    public void RefundAsync_ByInstruction_ReturnsAFaultedTaskInsteadOfThrowing()
    {
        var harness = new GatewayHarness();
        var instruction = new RefundInstruction(NowPaymentsSamples.OrderId, 1050, "refund-1", 0);

        var task = harness.Gateway.RefundAsync(instruction, CancellationToken.None);

        Assert.True(task.IsFaulted);
        Assert.IsType<NotSupportedException>(task.Exception!.InnerException);
    }

    /// <summary>
    /// A refund without an instruction is a caller error and throws at once.
    /// </summary>
    [Fact]
    public void RefundAsync_WithNoInstruction_Throws()
    {
        var harness = new GatewayHarness();

        Assert.Throws<ArgumentNullException>(() =>
        {
            _ = harness.Gateway.RefundAsync(null!, CancellationToken.None);
        });
    }
}
