using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Supabase.Storage.FileBuckets.ResumableUpload;

internal sealed class FullReadStream(Stream source) : Stream
{
    [ExcludeFromCodeCoverage]
    public override bool CanRead => source.CanRead;

    [ExcludeFromCodeCoverage]
    public override bool CanSeek => source.CanSeek;

    [ExcludeFromCodeCoverage]
    public override bool CanWrite => false;

    public override long Length => source.Length;

    public override long Position
    {
        get => source.Position;
        [ExcludeFromCodeCoverage]
        set => source.Position = value;
    }

    [ExcludeFromCodeCoverage]
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        var total = 0;
        int read;
        while (total < count && (read = await source.ReadAsync(buffer, offset + total, count - total, cancellationToken).ConfigureAwait(false)) > 0)
            total += read;

        return total;
    }

    public override long Seek(long offset, SeekOrigin origin) => source.Seek(offset, origin);

    [ExcludeFromCodeCoverage]
    public override void Flush()
    {
    }

    [ExcludeFromCodeCoverage]
    public override void SetLength(long value) => throw new NotSupportedException();

    [ExcludeFromCodeCoverage]
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
