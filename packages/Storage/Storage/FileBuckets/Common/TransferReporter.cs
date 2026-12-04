using System;
using System.Linq;
using System.Net.Http;

namespace Supabase.Storage.FileBuckets.Common;

internal sealed class TransferReporter(IProgress<TransferProgress>? progress, long? totalBytes)
{
    private readonly object gate = new();
    private bool closed;

    public static TransferReporter ForDownload(IProgress<TransferProgress>? progress, HttpResponseMessage response) =>
        new(progress, DownloadedTotal(response));

    public void Report(long bytesTransferred)
    {
        lock (this.gate)
        {
            if (!this.closed)
                progress?.Report(new TransferProgress { BytesTransferred = bytesTransferred, TotalBytes = totalBytes });
        }
    }

    public void Close()
    {
        lock (this.gate)
            this.closed = true;
    }

    private static long? DownloadedTotal(HttpResponseMessage response) =>
        response.Content.Headers.ContentEncoding.Any() ? null : response.Content.Headers.ContentLength;
}
