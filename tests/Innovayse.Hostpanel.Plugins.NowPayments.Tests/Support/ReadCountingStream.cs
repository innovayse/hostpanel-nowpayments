namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

/// <summary>
/// A read-only stream over a fixed set of bytes that counts how many of them were handed out, so a test can prove how
/// much of an answer the plugin read.
/// </summary>
internal sealed class ReadCountingStream : Stream
{
    /// <summary>
    /// The bytes the stream hands out.
    /// </summary>
    private readonly MemoryStream _inner;

    /// <summary>
    /// Initializes the stream.
    /// </summary>
    /// <param name="bytes">The bytes to hand out.</param>
    public ReadCountingStream(byte[] bytes)
    {
        _inner = new MemoryStream(bytes, writable: false);
    }

    /// <summary>
    /// Gets how many bytes have been read from the stream so far.
    /// </summary>
    public long BytesRead { get; private set; }

    /// <inheritdoc/>
    public override bool CanRead => true;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => false;

    /// <inheritdoc/>
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count)
    {
        var read = _inner.Read(buffer, offset, count);
        BytesRead += read;
        return read;
    }

    /// <inheritdoc/>
    public override int Read(Span<byte> buffer)
    {
        var read = _inner.Read(buffer);
        BytesRead += read;
        return read;
    }

    /// <inheritdoc/>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var read = await _inner.ReadAsync(buffer, cancellationToken);
        BytesRead += read;
        return read;
    }

    /// <inheritdoc/>
    public override void Flush()
    {
    }

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
        }

        base.Dispose(disposing);
    }
}
