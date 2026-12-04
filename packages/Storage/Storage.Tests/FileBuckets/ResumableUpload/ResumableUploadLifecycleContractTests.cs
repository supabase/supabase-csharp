using System;
using System.IO;
using System.Net.Http;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Storage.Tests.Support;
using Supabase.TestSupport;
using Supabase.Storage.FileBuckets.Common;
using Supabase.Storage.FileBuckets.ResumableUpload;
using FileOptions = Supabase.Storage.FileOptions;

namespace Storage.Tests.FileBuckets.ResumableUpload;

/// <summary>
/// Contract tests for pausing, resuming and cancelling a resumable upload, and for what each leaves behind.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ResumableUploadLifecycleContractTests : ResumableUploadContractFixture
{
    [TestMethod]
    public async Task PauseAsync_ShouldStopSendingAndKeepTheRecord_GivenAChunkInFlight()
    {
        var upload = await this.StartHeldAsync();
        await upload.PauseAsync();
        using (new AssertionScope())
        {
            upload.State.Should().Be(ResumableUploadState.Paused);
            upload.Completion.IsCompleted.Should().BeFalse();
            (await this.RecordsAsync()).Should().ContainSingle();
        }
    }

    [TestMethod]
    public async Task Resume_ShouldFinishFromTheServerOffset_GivenAPausedUpload()
    {
        var upload = await this.StartHeldAsync();
        await upload.PauseAsync();
        this.Server.HoldsChunksUntil!.SetResult(true);
        upload.Resume();
        var result = await upload.Completion;
        using (new AssertionScope())
        {
            result.ObjectId.Should().Be(TusServer.ObjectId);
            upload.State.Should().Be(ResumableUploadState.Completed);
            this.Server.Of("HEAD").Should().NotBeEmpty("a resumed upload starts with the offset the server confirms");
            this.Server.Of("POST").Should().ContainSingle();
        }
    }

    [TestMethod]
    public async Task PauseAsync_ShouldReturn_GivenTheUploadIsAlreadyPaused()
    {
        var upload = await this.StartHeldAsync();
        await upload.PauseAsync();
        await upload.PauseAsync().WaitAsync(TimeSpan.FromSeconds(10));
        upload.State.Should().Be(ResumableUploadState.Paused);
    }

    [TestMethod]
    public async Task PauseAsync_ShouldReturnAndKeepTheState_GivenTheUploadHasCompleted()
    {
        var upload = this.Start();
        await upload.Completion;
        await upload.PauseAsync();
        upload.State.Should().Be(ResumableUploadState.Completed);
    }

    [TestMethod]
    public async Task Resume_ShouldDoNothing_GivenARunningUpload()
    {
        var upload = this.Start();
        upload.Resume();
        (await upload.Completion).ObjectId.Should().Be(TusServer.ObjectId);
    }

    [TestMethod]
    public async Task PauseAsync_ShouldInterruptTheWaitBeforeARetry()
    {
        this.Server.ReplyAt("PATCH", 1, 500, "down");
        var upload = this.Start(new ResumableUploadOptions { ChunkSize = ChunkSize, RetryDelays = new[] { TimeSpan.FromSeconds(30) } });
        await this.UntilAsync(() => this.Server.Of("PATCH").Count == 1);
        await Task.Delay(200);
        await upload.PauseAsync();
        upload.Resume();
        (await upload.Completion).ObjectId.Should().Be(TusServer.ObjectId, "the wait that was interrupted is not served again");
    }

    [TestMethod]
    public async Task CancelAsync_ShouldTerminateTheUploadAndRemoveTheRecord_GivenAChunkInFlight()
    {
        var upload = await this.StartHeldAsync();
        var uploadUrl = (await this.RecordsAsync()).Single().UploadUrl;
        await upload.CancelAsync();
        using (new AssertionScope())
        {
            await FluentActions.Awaiting(() => upload.Completion).Should().ThrowAsync<OperationCanceledException>();
            upload.State.Should().Be(ResumableUploadState.Cancelled);
            this.Server.Of("DELETE").Should().ContainSingle().Which.Path.Should().Be(uploadUrl.AbsolutePath);
            (await this.RecordsAsync()).Should().BeEmpty();
        }
    }

    [TestMethod]
    public async Task CancelAsync_ShouldCancel_GivenAPausedUpload()
    {
        var upload = await this.StartHeldAsync();
        await upload.PauseAsync();
        await upload.CancelAsync();
        using (new AssertionScope())
        {
            await FluentActions.Awaiting(() => upload.Completion).Should().ThrowAsync<OperationCanceledException>();
            this.Server.Of("DELETE").Should().ContainSingle();
            (await this.RecordsAsync()).Should().BeEmpty();
        }
    }

    [TestMethod]
    public async Task CancelAsync_ShouldStillCancelAndRemoveTheRecord_GivenTheTerminationFails()
    {
        this.Server.ReplyNext("DELETE", 500, "down");
        var upload = await this.StartHeldAsync();
        await upload.CancelAsync();
        using (new AssertionScope())
        {
            await FluentActions.Awaiting(() => upload.Completion).Should().ThrowAsync<OperationCanceledException>();
            upload.State.Should().Be(ResumableUploadState.Cancelled);
            (await this.RecordsAsync()).Should().BeEmpty();
        }
    }

    [TestMethod]
    public async Task CancelAsync_ShouldStillCancel_GivenTheStoreCannotRemoveTheRecord()
    {
        var store = Substitute.For<IResumableUploadStore>();
        store.RemoveAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(_ => Task.FromException(new IOException("disk full")));
        this.Server.HoldsChunksUntil = new TaskCompletionSource<bool>();
        var upload = this.BucketWith(options => options.ResumableUploadStore = store).StartResumableUpload(Payload, ObjectPath, this.Options(), this.Quick);
        await this.UntilAsync(() => this.Server.ChunksReceived == 1);
        await upload.CancelAsync();
        await FluentActions.Awaiting(() => upload.Completion).Should().ThrowAsync<OperationCanceledException>();
        upload.State.Should().Be(ResumableUploadState.Cancelled);
    }

    [TestMethod]
    public async Task CancelAsync_ShouldReturnAndKeepTheState_GivenTheUploadHasEnded()
    {
        var completed = this.Start();
        await completed.Completion;
        await completed.CancelAsync();
        var cancelled = await this.StartHeldAsync();
        await cancelled.CancelAsync();
        await cancelled.CancelAsync();
        using (new AssertionScope())
        {
            completed.State.Should().Be(ResumableUploadState.Completed);
            cancelled.State.Should().Be(ResumableUploadState.Cancelled);
            this.Server.Of("DELETE").Should().ContainSingle();
        }
    }

    [TestMethod]
    public async Task Completion_ShouldBeCancelledWithoutAnyRequest_GivenATokenThatIsAlreadyCancelled()
    {
        var upload = this.Bucket.StartResumableUpload(Payload, ObjectPath, this.Options(), this.Quick, new CancellationToken(true));
        await FluentActions.Awaiting(() => upload.Completion).Should().ThrowAsync<OperationCanceledException>();
        using (new AssertionScope())
        {
            upload.State.Should().Be(ResumableUploadState.Cancelled);
            this.Server.Requests.Should().BeEmpty();
        }
    }

    [TestMethod]
    public async Task Completion_ShouldBeCancelledAndTerminated_GivenTheTokenIsCancelledDuringTheUpload()
    {
        this.Server.HoldsChunksUntil = new TaskCompletionSource<bool>();
        using var source = new CancellationTokenSource();
        var upload = this.Bucket.StartResumableUpload(Payload, ObjectPath, this.Options(), this.Quick, source.Token);
        await this.UntilAsync(() => this.Server.ChunksReceived == 1);
        source.Cancel();
        using (new AssertionScope())
        {
            await FluentActions.Awaiting(() => upload.Completion).Should().ThrowAsync<OperationCanceledException>();
            this.Server.Of("DELETE").Should().ContainSingle();
            (await this.RecordsAsync()).Should().BeEmpty();
        }
    }

    [TestMethod]
    public async Task Completion_ShouldKeepTheRecord_GivenTheRetriesRunOut()
    {
        for (var number = 1; number <= 3; number++)
            this.Server.ReplyAt("PATCH", number, 500, "down");

        var upload = this.Start();
        await FailureOf(upload.Completion);
        using (new AssertionScope())
        {
            upload.State.Should().Be(ResumableUploadState.Failed);
            (await this.RecordsAsync()).Should().ContainSingle("a failed upload can still be picked up again");
        }
    }

    [TestMethod]
    public async Task Completion_ShouldCloseTheLocalFile_GivenTheUploadEnds()
    {
        var completed = this.Bucket.StartResumableUpload(this.SourceFile, ObjectPath, this.Options(), this.Quick);
        await completed.Completion;
        this.ShouldBeAbleToReplaceTheSourceFile();
        this.Server.ReplyAt("PATCH", 4, 403, "denied");
        var failed = this.Bucket.StartResumableUpload(this.SourceFile, ObjectPath, this.Options(), this.Quick);
        await FailureOf(failed.Completion);
        this.ShouldBeAbleToReplaceTheSourceFile();
        var before = this.Server.ChunksReceived;
        this.Server.HoldsChunksUntil = new TaskCompletionSource<bool>();
        var cancelled = this.Bucket.StartResumableUpload(this.SourceFile, ObjectPath, this.Options(), this.Quick);
        await this.UntilAsync(() => this.Server.ChunksReceived > before);
        await cancelled.CancelAsync();
        this.ShouldBeAbleToReplaceTheSourceFile();
    }

    [TestMethod]
    public async Task Completion_ShouldLeaveTheCallersStreamOpen()
    {
        using var stream = new MemoryStream(Payload);
        await this.Bucket.StartResumableUpload(stream, ObjectPath, this.Options(), this.Quick).Completion;
        stream.CanRead.Should().BeTrue("the caller owns a stream it passed in");
    }

    [TestMethod]
    public async Task PauseAsync_ShouldStopBetweenChunks_GivenItIsCalledFromTheProgressCallback()
    {
        IResumableUpload? upload = null;
        var progress = Substitute.For<IProgress<TransferProgress>>();
        var pauses = 0;
        progress.When(p => p.Report(Arg.Any<TransferProgress>())).Do(call =>
        {
            if (Interlocked.Increment(ref pauses) == 1)
                _ = upload!.PauseAsync();
        });
        upload = this.Start(options: new FileOptions { Progress = progress });
        await this.UntilAsync(() => upload.State == ResumableUploadState.Paused);
        await Task.Delay(300);
        using (new AssertionScope())
        {
            upload.Completion.IsCompleted.Should().BeFalse();
            this.Server.Of("PATCH").Should().ContainSingle("the chunk after the pause was not sent");
        }

        upload.Resume();
        (await upload.Completion).ObjectId.Should().Be(TusServer.ObjectId);
    }

    [TestMethod]
    public async Task PauseAsync_ShouldReturn_GivenTheUploadIsResumedBeforeItHasStopped()
    {
        this.Server.HoldsChunksUntil = new TaskCompletionSource<bool>();
        var upload = this.Start();
        await this.UntilAsync(() => this.Server.ChunksReceived == 1);
        var pause = upload.PauseAsync();
        upload.Resume();
        await pause.WaitAsync(TimeSpan.FromSeconds(10));
        this.Server.HoldsChunksUntil.SetResult(true);
        (await upload.Completion).ObjectId.Should().Be(TusServer.ObjectId);
    }

    [TestMethod]
    public async Task PauseAsync_ShouldReturnOnlyOnceNothingIsInFlight()
    {
        var inFlight = new InFlightCountingHandler();
        var bucket = this.BucketWith(options => options.HttpUploadClient = new HttpClient(inFlight));
        this.Server.HoldsChunksUntil = new TaskCompletionSource<bool>();
        var upload = bucket.StartResumableUpload(Payload, ObjectPath, this.Options(), this.Quick);
        await this.UntilAsync(() => this.Server.ChunksReceived == 1);
        await upload.PauseAsync();
        inFlight.Count.Should().Be(0, "the chunk that was in flight has been aborted when the pause returns");
    }

    [TestMethod]
    public async Task Resume_ShouldNotMakeTheNextPauseReturnEarly_GivenARunningUpload()
    {
        var inFlight = new InFlightCountingHandler();
        var bucket = this.BucketWith(options => options.HttpUploadClient = new HttpClient(inFlight));
        this.Server.HoldsChunksUntil = new TaskCompletionSource<bool>();
        var upload = bucket.StartResumableUpload(Payload, ObjectPath, this.Options(), this.Quick);
        await this.UntilAsync(() => this.Server.ChunksReceived == 1);
        upload.Resume();
        await upload.PauseAsync();
        inFlight.Count.Should().Be(0);
    }

    [TestMethod]
    public async Task PauseAsync_ShouldNotResumeOnTheCallersContext_GivenAChunkInFlight()
    {
        this.Server.HoldsChunksUntil = new TaskCompletionSource<bool>();
        var upload = this.Start();
        await this.UntilAsync(() => this.Server.ChunksReceived == 1);
        BlockingCaller.Completes(() => upload.PauseAsync()).Should().BeTrue("an upload never resumes on the caller's synchronization context");
    }

    [TestMethod]
    public async Task CancelAsync_ShouldNotResumeOnTheCallersContext_GivenAChunkInFlight()
    {
        this.Server.HoldsChunksUntil = new TaskCompletionSource<bool>();
        var upload = this.Start();
        await this.UntilAsync(() => this.Server.ChunksReceived == 1);
        BlockingCaller.Completes(() => upload.CancelAsync()).Should().BeTrue("an upload never resumes on the caller's synchronization context");
    }

    [TestMethod]
    public async Task State_ShouldBeFailedAndNothingTerminated_GivenATimeoutThatEndsTheRetries()
    {
        var bucket = this.BucketWith(options => options.HttpUploadClient = new HttpClient(new FailingChunkHandler(new TaskCanceledException("timed out"))));
        var upload = bucket.StartResumableUpload(Payload, ObjectPath, this.Options(), new ResumableUploadOptions { ChunkSize = ChunkSize, RetryDelays = Array.Empty<TimeSpan>() });
        using (new AssertionScope())
        {
            (await FailureOf(upload.Completion)).Should().BeOfType<TaskCanceledException>();
            upload.State.Should().Be(ResumableUploadState.Failed, "a timeout is not a cancellation");
            this.Server.Of("DELETE").Should().BeEmpty();
        }
    }

    private async Task<IResumableUpload> StartHeldAsync()
    {
        var before = this.Server.ChunksReceived;
        this.Server.HoldsChunksUntil = new TaskCompletionSource<bool>();
        var upload = this.Start();
        await this.UntilAsync(() => this.Server.ChunksReceived > before);
        return upload;
    }

    private void ShouldBeAbleToReplaceTheSourceFile() =>
        FluentActions.Invoking(() => File.Open(this.SourceFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose())
            .Should().NotThrow("the caller can move or delete the file once the upload has ended");

    private sealed class InFlightCountingHandler : DelegatingHandler
    {
        private int inFlight;

        public InFlightCountingHandler() : base(new HttpClientHandler())
        {
        }

        public int Count => Volatile.Read(ref this.inFlight);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref this.inFlight);
            try
            {
                return await base.SendAsync(request, cancellationToken);
            }
            finally
            {
                Interlocked.Decrement(ref this.inFlight);
            }
        }
    }

    private sealed class FailingChunkHandler(Exception failure) : DelegatingHandler(new HttpClientHandler())
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            request.Method.Method == "PATCH" ? throw failure : base.SendAsync(request, cancellationToken);
    }
}
