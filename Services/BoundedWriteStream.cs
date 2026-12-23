namespace UltimateManager.Services;

/// <summary>
/// A write-only stream that rejects writes exceeding a fixed byte budget.
/// </summary>
internal sealed class BoundedWriteStream : Stream
{
    private readonly Stream _inner;
    private readonly long _maximumBytes;
    private readonly bool _leaveOpen;
    private long _writtenBytes;
    private bool _disposed;

    public BoundedWriteStream(Stream inner, long maximumBytes, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(inner);
        if (!inner.CanWrite)
            throw new ArgumentException("Le flux de destination doit être accessible en écriture.", nameof(inner));
        if (maximumBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumBytes));

        _inner = inner;
        _maximumBytes = maximumBytes;
        _leaveOpen = leaveOpen;
    }

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => !_disposed && _inner.CanWrite;
    public override long Length => throw new NotSupportedException();
    public override long Position
    {
        get => _writtenBytes;
        set => throw new NotSupportedException();
    }

    public override void Flush() => _inner.Flush();

    public override Task FlushAsync(CancellationToken cancellationToken) =>
        _inner.FlushAsync(cancellationToken);

    public override void Write(byte[] buffer, int offset, int count)
    {
        ValidateWrite(count);
        _inner.Write(buffer, offset, count);
        _writtenBytes += count;
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        ValidateWrite(buffer.Length);
        _inner.Write(buffer);
        _writtenBytes += buffer.Length;
    }

    public override async Task WriteAsync(
        byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ValidateWrite(count);
        await _inner.WriteAsync(buffer, offset, count, cancellationToken);
        _writtenBytes += count;
    }

    public override async ValueTask WriteAsync(
        ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ValidateWrite(buffer.Length);
        await _inner.WriteAsync(buffer, cancellationToken);
        _writtenBytes += buffer.Length;
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) =>
        throw new NotSupportedException();

    public override void SetLength(long value) =>
        throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (!_disposed && disposing && !_leaveOpen)
            _inner.Dispose();
        _disposed = true;
        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        if (!_disposed && !_leaveOpen)
            await _inner.DisposeAsync();
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    private void ValidateWrite(int count)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (count < 0 || count > _maximumBytes - _writtenBytes)
            throw new InvalidDataException("La sauvegarde dépasse la taille maximale autorisée.");
    }
}
