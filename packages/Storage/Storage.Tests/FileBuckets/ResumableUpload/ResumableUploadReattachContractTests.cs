using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage;
using Supabase.Storage.FileBuckets.ResumableUpload;
using Supabase.TestSupport;

namespace Storage.Tests.FileBuckets.ResumableUpload;

/// <summary>
/// Contract tests for listing the unfinished uploads of a bucket and picking one up again, for instance with a second client
/// on the same store.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ResumableUploadReattachContractTests : ResumableUploadContractFixture
{
    [TestMethod]
    public async Task ListResumableUploadsAsync_ShouldListOnlyTheRecordsOfTheBucket()
    {
        await this.PausedUploadAsync();
        var other = this.BucketWith(_ => { }, "other");
        using (new AssertionScope())
        {
            (await this.RecordsAsync()).Should().ContainSingle().Which.BucketId.Should().Be(BucketId);
            (await other.ListResumableUploadsAsync()).Should().BeEmpty();
        }
    }

    [TestMethod]
    public async Task ResumeResumableUploadAsync_ShouldSendOnlyWhatTheServerLacks_GivenASecondClientOnTheSameStore()
    {
        var record = await this.PausedUploadAsync();
        var held = this.Server.OffsetOfTheOnlyUpload;
        var afterRestart = this.BucketWith(_ => { });
        var resumed = await afterRestart.ResumeResumableUploadAsync(record.UploadId, this.SourceFile, this.Options(), this.Quick);
        var result = await resumed.Completion;
        using (new AssertionScope())
        {
            resumed.UploadId.Should().Be(record.UploadId);
            result.ObjectId.Should().Be(TusServer.ObjectId);
            this.Server.Of("POST").Should().ContainSingle("a reattached upload is not created again");
            this.Server.OffsetOfTheOnlyUpload.Should().Be(PayloadSize);
            this.Reports.First().BytesTransferred.Should().Be(held, "the first report is the offset the server confirms");
            (await afterRestart.ListResumableUploadsAsync()).Should().BeEmpty();
        }
    }

    [TestMethod]
    public async Task ResumeResumableUploadAsync_ShouldReadAStream_GivenAStreamOfTheSameSize()
    {
        var record = await this.PausedUploadAsync();
        using var stream = new MemoryStream(Payload);
        var resumed = await this.Bucket.ResumeResumableUploadAsync(record.UploadId, stream, this.Options(), this.Quick);
        await resumed.Completion;
        using (new AssertionScope())
        {
            stream.CanRead.Should().BeTrue("the caller owns a stream it passed in");
            this.Server.OffsetOfTheOnlyUpload.Should().Be(PayloadSize);
        }
    }

    [TestMethod]
    public async Task ResumeResumableUploadAsync_ShouldThrow_GivenAnInvalidOption()
    {
        var record = await this.PausedUploadAsync();
        var act = () => this.Bucket.ResumeResumableUploadAsync(record.UploadId, this.SourceFile, this.Options(), new ResumableUploadOptions { ChunkSize = 0 });
        (await act.Should().ThrowAsync<ArgumentException>()).WithParameterName("resumableOptions");
    }

    [TestMethod]
    public async Task ResumeResumableUploadAsync_ShouldThrow_GivenAnUnknownId()
    {
        var act = () => this.Bucket.ResumeResumableUploadAsync("unknown", this.SourceFile, this.Options(), this.Quick);
        (await act.Should().ThrowAsync<ArgumentException>()).WithParameterName("uploadId").And.Message.Should().Contain("No unfinished upload has the id unknown in this bucket");
    }

    [TestMethod]
    public async Task ResumeResumableUploadAsync_ShouldThrowAndCloseTheFile_GivenAFileOfAnotherSize()
    {
        var record = await this.PausedUploadAsync();
        await File.WriteAllBytesAsync(this.SourceFile, new byte[PayloadSize + 1]);
        var act = () => this.Bucket.ResumeResumableUploadAsync(record.UploadId, this.SourceFile, this.Options(), this.Quick);
        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithParameterName("source").And.Message.Should().Contain($"expects {PayloadSize} bytes, but the source has {PayloadSize + 1}");
            FluentActions.Invoking(() => File.Open(this.SourceFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose()).Should().NotThrow();
        }
    }

    [TestMethod]
    public async Task ResumeResumableUploadAsync_ShouldNotDisposeTheStream_GivenAStreamOfAnotherSize()
    {
        var record = await this.PausedUploadAsync();
        using var stream = new MemoryStream(new byte[PayloadSize + 1]);
        var act = () => this.Bucket.ResumeResumableUploadAsync(record.UploadId, stream, this.Options(), this.Quick);
        await act.Should().ThrowAsync<ArgumentException>();
        stream.CanRead.Should().BeTrue();
    }

    [TestMethod]
    public async Task ResumeResumableUploadAsync_ShouldCreateTheUploadAgainWithTheSameSettings_GivenTheServerForgotIt()
    {
        this.HoldChunks();
        var first = this.Bucket.StartResumableUpload(Payload, ObjectPath, this.Options(options => { options.Upsert = true; options.Metadata = new Dictionary<string, string> { ["k"] = "v" }; }), this.Quick);
        await this.PauseOnTheFirstChunkAsync(first);
        var record = (await this.RecordsAsync()).Single();
        this.Server.ExpireUploads();
        var resumed = await this.BucketWith(_ => { }).ResumeResumableUploadAsync(record.UploadId, this.SourceFile, this.Options(), this.Quick);
        await resumed.Completion;
        var created = this.Server.Of("POST").Last();
        using (new AssertionScope())
        {
            created.Headers["x-upsert"].Should().Be("true", "the record keeps the upsert flag");
            created.Headers["Upload-Metadata"].Should().Be(this.Server.Of("POST").First().Headers["Upload-Metadata"]);
        }
    }

    [TestMethod]
    public async Task ResumeResumableUploadAsync_ShouldSendTheSignature_GivenASignedUrl()
    {
        var signed = new UploadSignedUrl(new Uri($"{this.Server.StorageUrl}/object/upload/sign/{BucketId}/{ObjectPath}?token=abc"), "abc", ObjectPath);
        this.HoldChunks();
        var first = this.Bucket.StartResumableUpload(Payload, ObjectPath, this.Options(), new ResumableUploadOptions { ChunkSize = ChunkSize, SignedUrl = signed });
        await this.PauseOnTheFirstChunkAsync(first);
        var record = (await this.RecordsAsync()).Single();
        var resumed = await this.Bucket.ResumeResumableUploadAsync(record.UploadId, this.SourceFile, this.Options(), new ResumableUploadOptions { ChunkSize = ChunkSize, SignedUrl = signed });
        await resumed.Completion;
        this.Server.Of("HEAD").Should().OnlyContain(request => request.Headers["x-signature"] == "abc");
    }

    [TestMethod]
    public async Task ReattachCalls_ShouldNotResumeOnTheCallersContext()
    {
        var record = await this.PausedUploadAsync();
        using (new AssertionScope())
        {
            BlockingCaller.Completes(() => this.Bucket.ListResumableUploadsAsync()).Should().BeTrue();
            BlockingCaller.Completes(() => this.Bucket.ResumeResumableUploadAsync(record.UploadId, this.SourceFile, this.Options(), this.Quick)).Should().BeTrue();
        }
    }

    private async Task<ResumableUploadRecord> PausedUploadAsync()
    {
        this.HoldChunks();
        await this.PauseOnTheFirstChunkAsync(this.Start());
        return (await this.RecordsAsync()).Single();
    }

    private void HoldChunks() => this.Server.HoldsChunksUntil = new TaskCompletionSource<bool>();

    private async Task PauseOnTheFirstChunkAsync(IResumableUpload upload)
    {
        await this.UntilAsync(() => this.Server.ChunksReceived == 1);
        await upload.PauseAsync();
        this.Server.HoldsChunksUntil!.SetResult(true);
        await this.UntilAsync(() => this.Server.OffsetOfTheOnlyUpload == ChunkSize);
    }
}
