using Mistgate.Updater.Infrastructure.Http;
using OffiUtils;

namespace Mistgate.Updater.Paks;

/// <summary>
/// A pak on the CDN as a read-only random-access stream: reads become HTTP Range requests, so opening an index or reading one file
/// costs a few requests instead of the whole pak. Small reads go through a block cache; large reads are fetched as one range.
/// The pak reader reads synchronously; the boot path has no synchronization context, so blocking on the request is safe.
/// </summary>
public sealed class HttpRangeStream(LiveHttpClient http, string url, long length, CancellationToken ct) : RandomAccessStream
{
    private const int BlockSize = 256 * 1024;
    private const int MaxCachedBlocks = 16;

    private readonly Dictionary<long, byte[]> _blocks = [];
    private readonly Queue<long> _blockOrder = new();
    private readonly SemaphoreSlim _cacheGate = new(1, 1);

    private long _position;

    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool CanWrite => false;

    public override long Length => length;

    public override long Position
    {
        get => _position;
        set => _position = value;
    }

    public override int ReadAt(long position, byte[] buffer, int offset, int count)
    {
        return ReadAtAsync(position, buffer, offset, count, ct).GetAwaiter().GetResult();
    }

    public override async Task<int> ReadAtAsync(long position, byte[] buffer, int offset, int count, CancellationToken cancellation)
    {
        if (position >= length || count <= 0)
        {
            return 0;
        }

        count = (int)Math.Min(count, length - position);

        if (count >= BlockSize)
        {
            var range = await http.GetRangeAsync(url, position, count, cancellation);
            range.CopyTo(buffer, offset);

            return count;
        }

        return await ReadCachedAsync(position, buffer, offset, count, cancellation);
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        var read = ReadAt(_position, buffer, offset, count);
        _position += read;

        return read;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        _position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            _ => length + offset,
        };

        return _position;
    }

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private async Task<int> ReadCachedAsync(long position, byte[] buffer, int offset, int count, CancellationToken cancellation)
    {
        var done = 0;

        while (done < count)
        {
            var index = (position + done) / BlockSize;
            var block = await BlockAsync(index, cancellation);

            var inBlock = (int)(position + done - index * BlockSize);
            var take = Math.Min(count - done, block.Length - inBlock);
            Array.Copy(block, inBlock, buffer, offset + done, take);

            done += take;
        }

        return done;
    }

    private async Task<byte[]> BlockAsync(long index, CancellationToken cancellation)
    {
        await _cacheGate.WaitAsync(cancellation);

        try
        {
            if (_blocks.TryGetValue(index, out var cached))
            {
                return cached;
            }

            var start = index * BlockSize;
            var block = await http.GetRangeAsync(url, start, (int)Math.Min(BlockSize, length - start), cancellation);

            if (_blockOrder.Count == MaxCachedBlocks)
            {
                _blocks.Remove(_blockOrder.Dequeue());
            }

            _blocks[index] = block;
            _blockOrder.Enqueue(index);

            return block;
        }
        finally
        {
            _cacheGate.Release();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cacheGate.Dispose();
        }

        base.Dispose(disposing);
    }
}
