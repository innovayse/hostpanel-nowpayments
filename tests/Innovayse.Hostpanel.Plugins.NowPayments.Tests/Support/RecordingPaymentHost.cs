using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

/// <summary>
/// A host that offers the optional payment capability and records every order it was asked to read, so a test can see
/// whether a notification made the plugin ask.
/// </summary>
internal sealed class RecordingPaymentHost : FakePluginHost, IPluginHostPaymentApi
{
    /// <summary>
    /// Gets the gateway order ids the plugin asked the host to read, in order.
    /// </summary>
    public List<string> RequestedOrders { get; } = [];

    /// <summary>
    /// Gets or sets the exception every request throws, or <see langword="null"/> to accept requests.
    /// </summary>
    public Exception? Failure { get; set; }

    /// <inheritdoc/>
    public Task RequestOrderReadAsync(string gatewayOrderId, CancellationToken ct)
    {
        RequestedOrders.Add(gatewayOrderId);
        return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
    }
}
