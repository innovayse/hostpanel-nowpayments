using System.Net;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

/// <summary>
/// An answer body of a chosen size that records how many of its bytes were read, and that announces its length or not,
/// as a sized or a chunked answer does.
/// </summary>
internal sealed class TrackedContent : HttpContent
{
    /// <summary>
    /// The bytes of the body.
    /// </summary>
    private readonly byte[] _bytes;

    /// <summary>
    /// Whether the body states its length in its headers.
    /// </summary>
    private readonly bool _announcesLength;

    /// <summary>
    /// The stream the body is read through, which counts the bytes handed out.
    /// </summary>
    private readonly ReadCountingStream _stream;

    /// <summary>
    /// Initializes the body.
    /// </summary>
    /// <param name="length">The size of the body in bytes.</param>
    /// <param name="announcesLength">
    /// <see langword="true"/> to state the size in the headers, <see langword="false"/> to leave it unknown.
    /// </param>
    public TrackedContent(int length, bool announcesLength)
    {
        _bytes = new byte[length];
        Array.Fill(_bytes, (byte)' ');
        _announcesLength = announcesLength;
        _stream = new ReadCountingStream(_bytes);
    }

    /// <summary>
    /// Gets the size of the body in bytes.
    /// </summary>
    public int Length => _bytes.Length;

    /// <summary>
    /// Gets how many bytes of the body have been read so far.
    /// </summary>
    public long BytesRead => _stream.BytesRead;

    /// <inheritdoc/>
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        return stream.WriteAsync(_bytes, 0, _bytes.Length);
    }

    /// <inheritdoc/>
    protected override bool TryComputeLength(out long length)
    {
        length = _bytes.Length;
        return _announcesLength;
    }

    /// <inheritdoc/>
    protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<Stream>(_stream);
    }
}
