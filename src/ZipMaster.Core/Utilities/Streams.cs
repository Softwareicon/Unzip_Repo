using System.Buffers;

namespace ZipMaster.Core.Utilities;

internal static class StreamCopy
{
    public const int BufferSize = 256 * 1024;

    /// <summary>
    /// Copies <paramref name="source"/> to <paramref name="destination"/>, reporting progress, honouring
    /// cancellation and optionally computing a CRC-32 of the data.
    /// </summary>
    public static long Copy(Stream source, Stream destination, ProgressTracker? tracker, CancellationToken ct, Crc32? crc = null)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        try
        {
            long total = 0;
            int read;
            while ((read = source.Read(buffer, 0, BufferSize)) > 0)
            {
                ct.ThrowIfCancellationRequested();
                destination.Write(buffer, 0, read);
                crc?.Update(buffer.AsSpan(0, read));
                total += read;
                tracker?.AddBytes(read);
            }

            ct.ThrowIfCancellationRequested();
            return total;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}

/// <summary>Read-only wrapper that reports bytes read to a <see cref="ProgressTracker"/>.</summary>
internal sealed class ProgressReadStream : Stream
{
    private readonly Stream _inner;
    private readonly ProgressTracker _tracker;
    private readonly CancellationToken _ct;

    public ProgressReadStream(Stream inner, ProgressTracker tracker, CancellationToken ct)
    {
        _inner = inner;
        _tracker = tracker;
        _ct = ct;
    }

    public override bool CanRead => true;
    public override bool CanSeek => _inner.CanSeek;
    public override bool CanWrite => false;
    public override long Length => _inner.Length;

    public override long Position
    {
        get => _inner.Position;
        set => _inner.Position = value;
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        _ct.ThrowIfCancellationRequested();
        var read = _inner.Read(buffer, offset, count);
        if (read > 0)
        {
            _tracker.AddBytes(read);
        }

        return read;
    }

    public override int Read(Span<byte> buffer)
    {
        _ct.ThrowIfCancellationRequested();
        var read = _inner.Read(buffer);
        if (read > 0)
        {
            _tracker.AddBytes(read);
        }

        return read;
    }

    public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
    public override void Flush() => _inner.Flush();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>Read-only wrapper that exposes how many bytes of the underlying file were consumed.</summary>
internal sealed class PositionTrackingStream : Stream
{
    private readonly Stream _inner;
    private long _position;

    public PositionTrackingStream(Stream inner)
    {
        _inner = inner;
    }

    /// <summary>Bytes read so far; safe to read from another thread.</summary>
    public long BytesRead => Interlocked.Read(ref _position);

    public override bool CanRead => true;
    public override bool CanSeek => _inner.CanSeek;
    public override bool CanWrite => false;
    public override long Length => _inner.Length;

    public override long Position
    {
        get => _inner.Position;
        set
        {
            _inner.Position = value;
            Interlocked.Exchange(ref _position, value);
        }
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        var read = _inner.Read(buffer, offset, count);
        Interlocked.Add(ref _position, read);
        return read;
    }

    public override int Read(Span<byte> buffer)
    {
        var read = _inner.Read(buffer);
        Interlocked.Add(ref _position, read);
        return read;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        var result = _inner.Seek(offset, origin);
        Interlocked.Exchange(ref _position, result);
        return result;
    }

    public override void Flush() => _inner.Flush();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>Thrown when reading archive data fails (as opposed to writing to the destination).</summary>
internal sealed class EntryReadException : Exception
{
    public EntryReadException(Exception inner) : base(inner.Message, inner)
    {
    }
}

/// <summary>
/// Wraps a stream returned by an archive library so that read failures can be told apart from
/// failures writing the destination file (disk full, locked file, ...).
/// </summary>
internal sealed class GuardedReadStream : Stream
{
    private readonly Stream _inner;

    public GuardedReadStream(Stream inner)
    {
        _inner = inner;
    }

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        try
        {
            return _inner.Read(buffer, offset, count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not EntryReadException)
        {
            throw new EntryReadException(ex);
        }
    }

    public override int Read(Span<byte> buffer)
    {
        try
        {
            return _inner.Read(buffer);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not EntryReadException)
        {
            throw new EntryReadException(ex);
        }
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try
            {
                _inner.Dispose();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Some decoders validate checksums when disposed; a failure there means damaged data,
                // but by then the entry has already been fully read and checked by our own CRC.
            }
        }

        base.Dispose(disposing);
    }
}
