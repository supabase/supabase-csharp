using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using BirdMessenger;
using BirdMessenger.Collections;
using BirdMessenger.Events;
using Supabase.Core.ClientIdentification;
using Supabase.Core.Http;

namespace Supabase.Storage.FileBuckets.ResumableUpload;

internal sealed record CreatedUpload(Uri Location, HttpResponseMessage Response);

internal sealed record ServerUpload(long Offset, HttpResponseMessage Response);

internal sealed record PatchOutcome(long UploadedSize, HttpResponseMessage? Response, Exception? Failure);

// Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
internal sealed class ResumableUploadWire(
    HttpClient client,
    Uri endpoint,
    Func<CancellationToken, Task<IReadOnlyDictionary<string, string>>> headers,
    TracePropagation tracePropagation)
{
    private readonly ActivityTraceId traceId = OriginatedTraceIds.NewTraceId();

    /// <summary>The trace id of the <c>traceparent</c> the last request of the upload was sent with, or null when it had none.</summary>
    public string? SentTraceId { get; private set; }

    public async Task<CreatedUpload> CreateAsync(long size, IReadOnlyDictionary<string, string> metadata, CancellationToken cancellationToken)
    {
        var uploadMetadata = new MetadataCollection();
        foreach (var entry in metadata)
            uploadMetadata[entry.Key] = entry.Value;

        var created = await client.TusCreateAsync(
            new TusCreateRequestOption
            {
                Endpoint = endpoint,
                Metadata = uploadMetadata,
                UploadLength = size,
                OnPreSendRequestAsync = this.PreSend(cancellationToken),
            },
            cancellationToken).ConfigureAwait(false);
        return new CreatedUpload(created.FileLocation, created.OriginResponseMessage);
    }

    public async Task<ServerUpload> HeadAsync(Uri uploadUrl, CancellationToken cancellationToken)
    {
        var head = await client.TusHeadAsync(
            new TusHeadRequestOption { FileLocation = uploadUrl, OnPreSendRequestAsync = this.PreSend(cancellationToken) },
            cancellationToken).ConfigureAwait(false);
        return new ServerUpload(head.UploadOffset, head.OriginResponseMessage);
    }

    public async Task<PatchOutcome> PatchAsync(Uri uploadUrl, Stream source, int chunkSize, Action<long> onConfirmed, CancellationToken cancellationToken)
    {
        Exception? failure = null;
        var patched = await client.TusPatchAsync(
            new TusPatchRequestOption
            {
                FileLocation = uploadUrl,
                Stream = new FullReadStream(source),
                UploadBufferSize = (uint) chunkSize,
                UploadType = UploadType.Chunk,
                OnProgressAsync = confirmed =>
                {
                    onConfirmed(confirmed.UploadedSize);
                    return Task.CompletedTask;
                },
                OnFailedAsync = failed =>
                {
                    failure = failed.Exception;
                    return Task.CompletedTask;
                },
                OnPreSendRequestAsync = this.PreSend(cancellationToken),
            },
            cancellationToken).ConfigureAwait(false);
        return new PatchOutcome(patched.UploadedSize, patched.OriginResponseMessage, failure);
    }

    public Task DeleteAsync(Uri uploadUrl, CancellationToken cancellationToken) =>
        client.TusDeleteAsync(
            new TusDeleteRequestOption { FileLocation = uploadUrl, OnPreSendRequestAsync = this.PreSend(cancellationToken) },
            cancellationToken);

    private Func<PreSendRequestEvent, Task> PreSend(CancellationToken cancellationToken) => async preSend =>
    {
        foreach (var header in await headers(cancellationToken).ConfigureAwait(false))
            preSend.HttpRequestMsg.Headers.TryAddWithoutValidation(header.Key, header.Value);

        preSend.HttpRequestMsg.Headers.AddClientInfo(typeof(Client));
        TraceContext.Inject(preSend.HttpRequestMsg, endpoint, tracePropagation, this.traceId);
        this.SentTraceId = preSend.HttpRequestMsg.Headers.TraceId();
    };
}
