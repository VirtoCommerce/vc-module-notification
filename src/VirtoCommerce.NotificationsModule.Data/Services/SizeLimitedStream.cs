using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace VirtoCommerce.NotificationsModule.Data.Services;

/// <summary>
/// Read-only wrapper that throws once more than the given number of bytes has been read from the inner stream.
/// </summary>
public sealed class SizeLimitedStream(Stream innerStream, long maxSize, Func<Exception> createException) : Stream
{
    private long _totalRead;

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => innerStream.Length;

    public override long Position
    {
        get => _totalRead;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        return Count(innerStream.Read(buffer, offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        return Count(innerStream.Read(buffer));
    }

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        return Count(await innerStream.ReadAsync(buffer.AsMemory(offset, count), cancellationToken));
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        return Count(await innerStream.ReadAsync(buffer, cancellationToken));
    }

    public override void Flush()
    {
        // Read-only stream: nothing to flush.
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            innerStream.Dispose();
        }

        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        await innerStream.DisposeAsync();
        await base.DisposeAsync();
    }

    private int Count(int read)
    {
        _totalRead += read;

        if (_totalRead > maxSize)
        {
            throw createException();
        }

        return read;
    }
}
