using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Supabase.Storage.FileBuckets.Common;
using Supabase.Storage.Interfaces;

namespace Supabase.Storage.Extensions;

internal class ProgressableStreamContent : HttpContent, IProgressableStreamContent
{
    private Stream content;
    private int bufferSize;
    private readonly TransferReporter? reporter;
    private int attempts;

    public EventHandler<UploadState>? StateChanged;
    public IProgress<float>? Progress { get; private set; }

    public enum UploadState
    {
        PendingUpload,
        InProgress,
        PendingResponse,
        Complete
    }

    public ProgressableStreamContent(Stream content, int bufferSize, IProgress<float>? progress = null, TransferReporter? reporter = null)
    {
        if (content == null)
        {
            throw new ArgumentNullException(nameof(content));
        }

        if (bufferSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bufferSize));
        }

        if (progress == null)
        {
            progress = new Progress<float>();
        }

        this.content = content;
        this.bufferSize = bufferSize;

        this.Progress = progress;
        this.reporter = reporter;
    }

    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext context)
    {
        var buffer = new byte[this.bufferSize];
        decimal size = this.content.Length;
        decimal uploaded = 0;

        this.StateChanged?.Invoke(this, UploadState.PendingUpload);
        this.BeginAttempt();

        int length;
        while ((length = await this.content.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
        {
            uploaded += length;
            this.Progress?.Report(PercentOf(uploaded, size));

            await stream.WriteAsync(buffer, 0, length).ConfigureAwait(false);

            this.reporter?.Report((long) uploaded);
            this.StateChanged?.Invoke(this, UploadState.InProgress);
        }

        this.StateChanged?.Invoke(this, UploadState.PendingResponse);
    }

    private void BeginAttempt()
    {
        var resent = this.attempts++ > 0;
        if (resent)
            this.content.Position = 0;

        if (resent || this.content.Length == 0)
            this.reporter?.Report(0);
    }

    private static float PercentOf(decimal uploaded, decimal size) => (float) ((uploaded / size) * 100);

    protected override bool TryComputeLength(out long length)
    {
        length = this.content.Length;
        return length > 0;
    }
}
