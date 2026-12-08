using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Supabase.Storage;
using Supabase.Storage.FileBuckets.ResumableUpload;
using FileOptions = Supabase.Storage.FileOptions;

namespace Storage.Tests.FileBuckets.ResumableUpload;

/// <summary>
/// Pausing, resuming and cancelling a resumable upload from a host with no thread pool (Unity WebGL): every step
/// must finish on the calling thread, before the call returns, because nothing else would ever run it.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class ResumableUploadSingleThreadedHostTests
{
    private const int PayloadSize = 10_000;

    private readonly HeldChunkHandler handler = new();

    [TestMethod]
    public async Task PauseAsync_ShouldCompleteBeforeItReturns_GivenAHostWithNoThreadPool()
    {
        var upload = await this.StartHeldAsync();
        var pause = OnHostWithNoThreadPool(upload.PauseAsync);
        using (new AssertionScope())
        {
            pause.IsCompletedSuccessfully.Should().BeTrue("nothing would ever run a continuation queued to the thread pool");
            this.handler.AbortedOnThread.Should().Be(Environment.CurrentManagedThreadId, "the aborted chunk unwinds on the thread that paused");
            upload.State.Should().Be(ResumableUploadState.Paused);
        }
    }

    [TestMethod]
    public async Task Resume_ShouldSendTheNextChunkBeforeItReturns_GivenAHostWithNoThreadPool()
    {
        var upload = await this.StartHeldAsync();
        await upload.PauseAsync();
        var chunksWhenResumeReturned = OnHostWithNoThreadPool(() =>
        {
            upload.Resume();
            return this.handler.Chunks;
        });
        using (new AssertionScope())
        {
            chunksWhenResumeReturned.Should().Be(2, "the resumed upload sends its next chunk on the thread that resumed it");
            upload.State.Should().Be(ResumableUploadState.Running);
        }
    }

    [TestMethod]
    public async Task CancelAsync_ShouldCompleteBeforeItReturns_GivenAHostWithNoThreadPool()
    {
        var upload = await this.StartHeldAsync();
        var cancel = OnHostWithNoThreadPool(upload.CancelAsync);
        using (new AssertionScope())
        {
            cancel.IsCompletedSuccessfully.Should().BeTrue("nothing would ever run a continuation queued to the thread pool");
            upload.Completion.IsCanceled.Should().BeTrue();
            upload.State.Should().Be(ResumableUploadState.Cancelled);
            this.handler.Terminations.Should().Be(1);
        }
    }

    [TestMethod]
    public async Task CancelAsync_ShouldCompleteBeforeItReturns_GivenAPausedUploadOnAHostWithNoThreadPool()
    {
        var upload = await this.StartHeldAsync();
        await upload.PauseAsync();
        var cancel = OnHostWithNoThreadPool(upload.CancelAsync);
        using (new AssertionScope())
        {
            cancel.IsCompletedSuccessfully.Should().BeTrue("nothing would ever run a continuation queued to the thread pool");
            upload.Completion.IsCanceled.Should().BeTrue();
            this.handler.Terminations.Should().Be(1);
        }
    }

    private static T OnHostWithNoThreadPool<T>(Func<T> call)
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new UnpumpedContext());
        try
        {
            return call();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    private async Task<IResumableUpload> StartHeldAsync()
    {
        var options = new ClientOptions
        {
            HttpUploadClient = new HttpClient(this.handler),
            ResumableUploadStore = Substitute.For<IResumableUploadStore>(),
        };
        var bucket = new Client("http://localhost/storage/v1", options, new Dictionary<string, string> { { "Authorization", "Bearer test-key" } }).From("bucket");
        var upload = bucket.StartResumableUpload(new byte[PayloadSize], "a.bin", new FileOptions(), new ResumableUploadOptions { ChunkSize = 4096 });
        var until = DateTime.UtcNow + TimeSpan.FromSeconds(20);
        while (this.handler.Chunks == 0)
        {
            DateTime.UtcNow.Should().BeBefore(until, "the first chunk is sent");
            await Task.Delay(20);
        }

        return upload;
    }

    private sealed class UnpumpedContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
        {
        }
    }

    private sealed class HeldChunkHandler : HttpMessageHandler
    {
        private int chunks;
        private int terminations;
        private int abortedOnThread;

        public int Chunks => Volatile.Read(ref this.chunks);

        public int AbortedOnThread => Volatile.Read(ref this.abortedOnThread);

        public int Terminations => Volatile.Read(ref this.terminations);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            switch (request.Method.Method)
            {
                case "POST":
                    var created = Tus(HttpStatusCode.Created);
                    created.Headers.Location = new Uri("http://localhost/storage/v1/upload/resumable/upload-1");
                    return Task.FromResult(created);
                case "HEAD":
                    var head = Tus(HttpStatusCode.OK);
                    head.Headers.TryAddWithoutValidation("Upload-Offset", "0");
                    head.Headers.TryAddWithoutValidation("Upload-Length", PayloadSize.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    return Task.FromResult(head);
                case "PATCH":
                    return this.HoldUntilAbortedAsync(cancellationToken);
                default:
                    Interlocked.Increment(ref this.terminations);
                    return Task.FromResult(Tus(HttpStatusCode.NoContent));
            }
        }

        private async Task<HttpResponseMessage> HoldUntilAbortedAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref this.chunks);
            var held = new TaskCompletionSource<HttpResponseMessage>();
            using var abort = cancellationToken.Register(() => held.TrySetCanceled(cancellationToken));
            try
            {
                return await held.Task.ConfigureAwait(false);
            }
            finally
            {
                Volatile.Write(ref this.abortedOnThread, Environment.CurrentManagedThreadId);
            }
        }

        private static HttpResponseMessage Tus(HttpStatusCode status)
        {
            var response = new HttpResponseMessage(status);
            response.Headers.TryAddWithoutValidation("Tus-Resumable", "1.0.0");
            return response;
        }
    }
}
