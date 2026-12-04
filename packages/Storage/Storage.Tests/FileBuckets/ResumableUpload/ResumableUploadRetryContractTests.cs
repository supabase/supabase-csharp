using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage.Exceptions;
using Supabase.Storage.FileBuckets.ResumableUpload;

namespace Storage.Tests.FileBuckets.ResumableUpload;

/// <summary>
/// Contract tests for how a resumable upload recovers from a failed chunk: the answers it retries, how long it waits,
/// when it gives up, and what it does when the server forgot the upload.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ResumableUploadRetryContractTests : ResumableUploadContractFixture
{
    [TestMethod]
    [DataRow(408)]
    [DataRow(429)]
    [DataRow(500)]
    [DataRow(503)]
    public async Task Completion_ShouldResyncAndFinish_GivenAChunkFailsOnceWithATemporaryStatus(int status)
    {
        this.Server.ReplyAt("PATCH", 2, status, "try again");
        await this.Start().Completion;
        using (new AssertionScope())
        {
            this.Reports.Select(report => report.BytesTransferred).Should().Equal(new long[] { ChunkSize, 2 * ChunkSize, PayloadSize }, "a resync that finds the same offset reports nothing new");
            this.Server.Of("HEAD").Should().NotBeEmpty("a retry asks the server where it stands");
            this.Server.OffsetOfTheOnlyUpload.Should().Be(PayloadSize);
        }
    }

    [TestMethod]
    public async Task Completion_ShouldResyncAndFinish_GivenAnOffsetMismatch()
    {
        this.Server.ReplyAt("PATCH", 1, 409, "Upload-Offset conflict");
        await this.Start().Completion;
        this.Server.OffsetOfTheOnlyUpload.Should().Be(PayloadSize);
    }

    [TestMethod]
    [DataRow(typeof(HttpRequestException))]
    [DataRow(typeof(TaskCanceledException))]
    public async Task Completion_ShouldResyncAndFinish_GivenAChunkFailsInTransport(Type failure)
    {
        var bucket = this.BucketWith(options => options.HttpUploadClient = new HttpClient(new FailingFirstChunkHandler((Exception) Activator.CreateInstance(failure)!)));
        await bucket.StartResumableUpload(Payload, ObjectPath, this.Options(), this.Quick).Completion;
        this.Server.OffsetOfTheOnlyUpload.Should().Be(PayloadSize);
    }

    private sealed class FailingFirstChunkHandler(Exception failure) : DelegatingHandler(new HttpClientHandler())
    {
        private int chunks;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            request.Method.Method == "PATCH" && Interlocked.Increment(ref this.chunks) == 1
                ? throw failure
                : base.SendAsync(request, cancellationToken);
    }

    [TestMethod]
    public async Task Completion_ShouldFailWithTheLastError_GivenTheDelaysAreUsedUp()
    {
        for (var number = 1; number <= 3; number++)
            this.Server.ReplyAt("PATCH", number, 500, "down");

        var thrown = await FailureOf(this.Start().Completion);
        using (new AssertionScope())
        {
            thrown.Should().BeOfType<SupabaseStorageException>().Which.Should().Match<SupabaseStorageException>(error => error.StatusCode == 500 && error.Reason == FailureHint.Reason.Internal);
            this.Server.Of("PATCH").Should().HaveCount(3, "the first attempt and one retry for each delay");
        }
    }

    [TestMethod]
    public async Task Completion_ShouldFailWithoutRetrying_GivenNoDelays()
    {
        this.Server.ReplyAt("PATCH", 1, 500, "down");
        var thrown = await FailureOf(this.Start(new ResumableUploadOptions { ChunkSize = ChunkSize, RetryDelays = Array.Empty<TimeSpan>() }).Completion);
        using (new AssertionScope())
        {
            thrown.Should().BeOfType<SupabaseStorageException>();
            this.Server.Of("PATCH").Should().ContainSingle();
        }
    }

    [TestMethod]
    public async Task Completion_ShouldWaitTheDelayBeforeEachRetry()
    {
        this.Server.ReplyAt("PATCH", 1, 500, "down");
        this.Server.ReplyAt("PATCH", 2, 500, "down");
        var upload = this.Start(new ResumableUploadOptions { ChunkSize = ChunkSize, RetryDelays = new[] { TimeSpan.Zero, TimeSpan.FromSeconds(5) } });
        await this.UntilAsync(() => this.Server.Of("PATCH").Count == 2);
        await Task.Delay(300);
        upload.Completion.IsCompleted.Should().BeFalse("the second retry waits for its delay");
        this.Time.Advance(TimeSpan.FromSeconds(4));
        await Task.Delay(300);
        upload.Completion.IsCompleted.Should().BeFalse("four seconds is not the delay");
        this.Time.Advance(TimeSpan.FromSeconds(1));
        (await upload.Completion).ObjectId.Should().Be(TusServerObjectId);
    }

    [TestMethod]
    public async Task Completion_ShouldFailWithTheLastError_GivenTheBudgetIsSpent()
    {
        this.Time.AutoAdvanceAmount = TimeSpan.FromSeconds(120);
        this.Server.ReplyAt("PATCH", 1, 500, "down");
        var thrown = await FailureOf(this.Start(new ResumableUploadOptions { ChunkSize = ChunkSize, RetryBudget = TimeSpan.FromSeconds(60) }).Completion);
        using (new AssertionScope())
        {
            thrown.Should().BeOfType<SupabaseStorageException>().Which.StatusCode.Should().Be(500);
            this.Server.Of("PATCH").Should().ContainSingle("the budget ends the retries before the delays do");
        }
    }

    [TestMethod]
    public async Task Completion_ShouldFinish_GivenEachChunkFailsOnceAndTheDelaysResetAfterEachSuccess()
    {
        this.Server.ReplyAt("PATCH", 1, 500, "down");
        this.Server.ReplyAt("PATCH", 3, 500, "down");
        this.Server.ReplyAt("PATCH", 5, 500, "down");
        await this.Start(new ResumableUploadOptions { ChunkSize = ChunkSize, RetryDelays = new[] { TimeSpan.Zero } }).Completion;
        this.Server.OffsetOfTheOnlyUpload.Should().Be(PayloadSize);
    }

    [TestMethod]
    public async Task Completion_ShouldFinish_GivenTheBudgetStartsAgainAfterAChunkSucceeds()
    {
        this.Time.AutoAdvanceAmount = TimeSpan.FromSeconds(20);
        this.Server.ReplyAt("PATCH", 1, 500, "down");
        this.Server.ReplyAt("PATCH", 3, 500, "down");
        var delays = new[] { TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero };
        await this.Start(new ResumableUploadOptions { ChunkSize = ChunkSize, RetryDelays = delays, RetryBudget = TimeSpan.FromSeconds(60) }).Completion;
        this.Server.OffsetOfTheOnlyUpload.Should().Be(PayloadSize);
    }

    [TestMethod]
    public async Task Completion_ShouldCountTheBudgetFromTheFirstFailureOfTheChunk()
    {
        this.Time.AutoAdvanceAmount = TimeSpan.FromSeconds(30);
        for (var number = 1; number <= 6; number++)
            this.Server.ReplyAt("PATCH", number, 500, "down");

        var delays = Enumerable.Repeat(TimeSpan.Zero, 5).ToArray();
        await FailureOf(this.Start(new ResumableUploadOptions { ChunkSize = ChunkSize, RetryDelays = delays, RetryBudget = TimeSpan.FromSeconds(60) }).Completion);
        this.Server.Of("PATCH").Should().HaveCount(2, "the budget is spent exactly when the elapsed time reaches it");
    }

    [TestMethod]
    public async Task Completion_ShouldFailAndForgetTheRecord_GivenTheUploadCannotBeCreatedAgain()
    {
        this.Server.ReplyAt("PATCH", 1, 404, "Not found");
        this.Server.ReplyAt("POST", 2, 500, "down");
        var upload = this.Start();
        using (new AssertionScope())
        {
            (await FailureOf(upload.Completion)).Should().BeOfType<SupabaseStorageException>().Which.StatusCode.Should().Be(500);
            (await this.RecordsAsync()).Should().BeEmpty("the record of an upload the server forgot is not kept");
        }
    }

    [TestMethod]
    public async Task Completion_ShouldCompleteFromTheHeadWithoutAChunk_GivenAnEmptyFileThatCreationDoesNotAnnounce()
    {
        this.Server.AnnouncesCompletion = false;
        var result = await this.Bucket.StartResumableUpload(Array.Empty<byte>(), ObjectPath, this.Options(), this.Quick).Completion;
        using (new AssertionScope())
        {
            result.ObjectId.Should().Be(TusServerObjectId);
            this.Server.Requests.Select(request => request.Method).Should().Equal("POST", "HEAD");
        }
    }

    [TestMethod]
    public async Task Completion_ShouldReportTheLowerOffset_GivenTheServerHoldsLessThanReported()
    {
        this.Server.ReplyAt("PATCH", 2, 500, "down");
        var upload = this.Start(new ResumableUploadOptions { ChunkSize = ChunkSize, RetryDelays = new[] { TimeSpan.FromSeconds(5) } });
        await this.UntilAsync(() => this.Server.Of("PATCH").Count == 2);
        await Task.Delay(200);
        this.Server.RewindTheOnlyUpload(ChunkSize / 2);
        this.Time.Advance(TimeSpan.FromSeconds(5));
        await upload.Completion;
        this.Reports.Select(report => report.BytesTransferred).Should().Contain(ChunkSize / 2, "after a resync the count can go down, and the lower value is reported");
    }

    [TestMethod]
    [DataRow(404)]
    [DataRow(410)]
    public async Task Completion_ShouldCreateTheUploadAgainFromZero_GivenTheServerForgotIt(int status)
    {
        this.Server.ReplyAt("PATCH", 2, status, "Not found");
        var upload = this.Start();
        var result = await upload.Completion;
        using (new AssertionScope())
        {
            result.ObjectId.Should().Be(TusServerObjectId);
            this.Server.Of("POST").Should().HaveCount(2, "an expired upload is created again, not failed");
            this.Reports.Select(report => report.BytesTransferred).Should().Equal(new long[] { ChunkSize, 0, ChunkSize, 2 * ChunkSize, PayloadSize }, "progress starts again from zero");
            (await this.RecordsAsync()).Should().BeEmpty();
        }
    }

    [TestMethod]
    public async Task Completion_ShouldCompleteFromTheHead_GivenTheAnswerToTheLastChunkWasLost()
    {
        this.Server.LoseTheResponseAt("PATCH", 3);
        var result = await this.Start().Completion;
        using (new AssertionScope())
        {
            result.ObjectId.Should().Be(TusServerObjectId);
            this.Server.Of("PATCH").Should().HaveCount(3, "the bytes the server holds are never sent twice");
            this.Reports.Last().BytesTransferred.Should().Be(PayloadSize);
        }
    }

    [TestMethod]
    public async Task Completion_ShouldFailAsNotCommitted_GivenTheAnswerToTheLastChunkWasLostAndNoObjectExists()
    {
        this.Server.CommitsObjects = false;
        this.Server.LoseTheResponseAt("PATCH", 3);
        var thrown = await FailureOf(this.Start().Completion);
        thrown.Should().BeOfType<SupabaseStorageException>().Which.Reason.Should().Be(FailureHint.Reason.UploadNotCommitted);
    }

    private static string TusServerObjectId => Storage.Tests.Support.TusServer.ObjectId;
}
