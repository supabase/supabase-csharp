using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Storage.FileBuckets.Common;

namespace Supabase.Storage.FileBuckets.DownloadStream;

internal sealed class DownloadBodyStream(Stream body, HttpResponseMessage response, TransferReporter reporter) : Stream
{
    private long bytesRead;

    public override bool CanRead => body.CanRead;

    [ExcludeFromCodeCoverage]
    public override bool CanSeek => false;

    [ExcludeFromCodeCoverage]
    public override bool CanWrite => false;

    [ExcludeFromCodeCoverage]
    public override long Length => throw new NotSupportedException();

    [ExcludeFromCodeCoverage]
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        int read;
        try
        {
            read = body.Read(buffer, offset, count);
        }
        catch (IOException e)
        {
            reporter.Close();
            throw ConnectionFailure(e);
        }
        catch
        {
            reporter.Close();
            throw;
        }

        return this.Count(read, count);
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        this.ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        int read;
        try
        {
            read = await body.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException e)
        {
            reporter.Close();
            throw ConnectionFailure(e);
        }
        catch
        {
            reporter.Close();
            throw;
        }

        return this.Count(read, buffer.Length);
    }

    [ExcludeFromCodeCoverage]
    public override void Flush()
    {
    }

    [ExcludeFromCodeCoverage]
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    [ExcludeFromCodeCoverage]
    public override void SetLength(long value) => throw new NotSupportedException();

    [ExcludeFromCodeCoverage]
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        reporter.Close();
        response.Dispose();
    }

    private int Count(int read, int requested)
    {
        this.bytesRead += read;
        if (read > 0 || this.bytesRead == 0 && requested > 0)
            reporter.Report(this.bytesRead);

        if (read == 0 && requested > 0)
            reporter.Close();

        return read;
    }

    private static HttpRequestException ConnectionFailure(IOException e) => new(e.Message, e);
}
