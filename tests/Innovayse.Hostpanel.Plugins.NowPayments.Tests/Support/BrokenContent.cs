using System.Net;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

/// <summary>
/// An answer body that breaks off once the headers are read, the way a connection that drops mid body does: reading it
/// fails with an <see cref="IOException"/> whose text quotes a secret, so a test can prove the text is never kept.
/// </summary>
internal sealed class BrokenContent : HttpContent
{
    /// <summary>
    /// The text of the failure, which a test looks for in everything the plugin reports.
    /// </summary>
    public const string FaultText = "connection-reset-secret-detail";

    /// <inheritdoc/>
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        throw new IOException(FaultText);
    }

    /// <inheritdoc/>
    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }

    /// <inheritdoc/>
    protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken)
    {
        return Task.FromException<Stream>(new IOException(FaultText));
    }
}
