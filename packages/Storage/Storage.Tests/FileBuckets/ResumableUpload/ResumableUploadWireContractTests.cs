using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Storage.Tests.Support;
using Supabase.Storage;
using Supabase.Storage.Exceptions;
using Supabase.Storage.FileBuckets.Common;
using Supabase.Storage.FileBuckets.ResumableUpload;

namespace Storage.Tests.FileBuckets.ResumableUpload;

/// <summary>
/// Contract tests for the requests a resumable upload sends and the result it reads back from the answers.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ResumableUploadWireContractTests : ResumableUploadContractFixture
{
    [TestMethod]
    public async Task StartResumableUpload_ShouldCreateThenSendEveryChunkThenCommit_GivenBytes()
    {
        var result = await this.Start().Completion;
        using (new AssertionScope())
        {
            result.Should().Be(new ResumableUploadResult { Path = $"{BucketId}/{ObjectPath}", ObjectId = TusServer.ObjectId, VersionId = TusServer.VersionId });
            this.Server.Of("POST").Should().ContainSingle().Which.Headers["Upload-Length"].Should().Be(PayloadSize.ToString());
            this.Server.Of("PATCH").Select(request => request.BodyLength).Should().Equal(ChunkSize, ChunkSize, PayloadSize - 2 * ChunkSize);
            this.Server.Requests.Should().OnlyContain(request => request.Headers["Authorization"] == $"Bearer {Token}" && request.Headers["Tus-Resumable"] == "1.0.0");
        }
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldSendTheObjectInTheUploadMetadata()
    {
        await this.Start(options: this.Options(options => { options.CacheControl = "120"; options.Metadata = new Dictionary<string, string> { ["k"] = "v" }; })).Completion;
        this.MetadataSent().Should().Equal(new Dictionary<string, string>
        {
            ["bucketName"] = BucketId,
            ["objectName"] = ObjectPath,
            ["contentType"] = "application/octet-stream",
            ["cacheControl"] = "120",
            ["metadata"] = """{"k":"v"}""",
        });
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldSendUpsertOnEveryRequest_GivenUpsert()
    {
        await this.Start(options: this.Options(options => options.Upsert = true)).Completion;
        this.Server.Requests.Should().OnlyContain(request => request.Headers.ContainsKey("x-upsert") && request.Headers["x-upsert"] == "true");
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldNotSendUpsert_GivenNoUpsert()
    {
        await this.Start().Completion;
        this.Server.Requests.Should().NotContain(request => request.Headers.ContainsKey("x-upsert"));
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldPostToTheSignedRouteWithTheSignatureOnly_GivenASignedUrl()
    {
        var signed = new UploadSignedUrl(new Uri($"{this.Server.StorageUrl}/object/upload/sign/{BucketId}/{ObjectPath}?token=abc"), "abc", ObjectPath);
        await this.Start(new ResumableUploadOptions { ChunkSize = ChunkSize, SignedUrl = signed }, this.Options(options => options.Upsert = true)).Completion;
        using (new AssertionScope())
        {
            this.Server.Of("POST").Should().ContainSingle().Which.Path.Should().Be("/storage/v1/upload/resumable/sign");
            this.Server.Requests.Should().OnlyContain(request => request.Headers["x-signature"] == "abc");
            this.Server.Requests.Should().NotContain(request => request.Headers.ContainsKey("x-upsert"), "the signed URL fixes the upsert flag");
        }
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldSendTheCustomHeaders_GivenFileOptionsHeaders()
    {
        await this.Start(options: this.Options(options => options.Headers = new Dictionary<string, string> { ["x-custom"] = "yes" })).Completion;
        this.Server.Requests.Should().OnlyContain(request => request.Headers["x-custom"] == "yes");
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldTakeTheTokenFromTheAccessTokenCallbackOnEveryRequest()
    {
        var calls = 0;
        var bucket = this.BucketWith(options => options.RetrieveAccessToken = _ => Task.FromResult<string?>($"token-{Interlocked.Increment(ref calls)}"));
        await bucket.StartResumableUpload(Payload, ObjectPath, this.Options(), this.Quick).Completion;
        this.Server.Requests.Select(request => request.Headers["Authorization"]).Should().OnlyHaveUniqueItems("a token that rotates during a long upload is read again for every request");
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldStoreAnEmptyObjectWithoutARecord_GivenAnEmptyBody()
    {
        var result = await this.Bucket.StartResumableUpload(Array.Empty<byte>(), ObjectPath, this.Options(), this.Quick).Completion;
        using (new AssertionScope())
        {
            result.ObjectId.Should().Be(TusServer.ObjectId);
            this.Server.Requests.Select(request => request.Method).Should().Equal("POST");
            this.Reports.Should().Equal(new TransferProgress { BytesTransferred = 0, TotalBytes = 0 });
            (await this.RecordsAsync()).Should().BeEmpty("an upload finished by its creation never writes a record");
        }
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldCompleteFromTheHead_GivenTheLastChunkIsNotAnnounced()
    {
        this.Server.AnnouncesCompletion = false;
        var result = await this.Start().Completion;
        using (new AssertionScope())
        {
            result.ObjectId.Should().Be(TusServer.ObjectId);
            this.Server.Of("HEAD").Should().NotBeEmpty("without Tus-Complete the server is asked what it holds");
        }
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldFailAsNotCommitted_GivenEveryByteIsStoredWithoutAnObject()
    {
        this.Server.AnnouncesCompletion = false;
        this.Server.CommitsObjects = false;
        var thrown = await FailureOf(this.Start().Completion);
        thrown.Should().BeOfType<SupabaseStorageException>().Which.Should().Match<SupabaseStorageException>(error => error.Reason == FailureHint.Reason.UploadNotCommitted && error.Message.Contains("did not commit"));
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldReportNoObjectId_GivenACompleteAnswerWithoutIds()
    {
        this.Server.CommitsObjects = false;
        var result = await this.Start().Completion;
        using (new AssertionScope())
        {
            result.ObjectId.Should().BeNull();
            result.VersionId.Should().BeNull();
            (await this.RecordsAsync()).Should().BeEmpty();
        }
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldSaveTheRecordBeforeTheFirstChunkAndRemoveItOnCompletion()
    {
        var store = Substitute.For<IResumableUploadStore>();
        var chunksSentWhenSaved = -1;
        ResumableUploadRecord? saved = null;
        store.When(s => s.SaveAsync(Arg.Any<ResumableUploadRecord>(), Arg.Any<CancellationToken>())).Do(call =>
        {
            chunksSentWhenSaved = this.Server.Of("PATCH").Count;
            saved = call.Arg<ResumableUploadRecord>();
        });
        var bucket = this.BucketWith(options => options.ResumableUploadStore = store);
        var upload = bucket.StartResumableUpload(Payload, ObjectPath, this.Options(options => { options.Upsert = true; options.Metadata = new Dictionary<string, string> { ["k"] = "v" }; }), this.Quick);
        await upload.Completion;
        using (new AssertionScope())
        {
            chunksSentWhenSaved.Should().Be(0);
            saved.Should().BeEquivalentTo(new ResumableUploadRecord
            {
                UploadId = upload.UploadId,
                UploadUrl = new Uri($"{this.Server.StorageUrl}/upload/resumable/upload-1"),
                BucketId = BucketId,
                ObjectPath = ObjectPath,
                Size = PayloadSize,
                Upsert = true,
                Metadata = this.MetadataSent(),
                CreatedAt = this.Time.GetUtcNow(),
            });
            await store.Received(1).RemoveAsync(upload.UploadId, Arg.Any<CancellationToken>());
        }
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldSendFullChunks_GivenAStreamThatReadsLessThanAsked()
    {
        var inner = new MemoryStream(Payload);
        var stream = Substitute.For<Stream>();
        stream.CanRead.Returns(true);
        stream.CanSeek.Returns(true);
        stream.Length.Returns(inner.Length);
        stream.Position.Returns(_ => inner.Position);
        stream.When(s => s.Position = Arg.Any<long>()).Do(call => inner.Position = call.Arg<long>());
        stream.Seek(Arg.Any<long>(), Arg.Any<SeekOrigin>()).Returns(call => inner.Seek(call.ArgAt<long>(0), call.ArgAt<SeekOrigin>(1)));
        stream.ReadAsync(Arg.Any<byte[]>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(inner.Read(call.ArgAt<byte[]>(0), call.ArgAt<int>(1), Math.Min(call.ArgAt<int>(2), 1000))));
        await this.Bucket.StartResumableUpload(stream, ObjectPath, this.Options(), this.Quick).Completion;
        this.Server.Of("PATCH").Select(request => request.BodyLength).Should().Equal(new[] { ChunkSize, ChunkSize, PayloadSize - 2 * ChunkSize });
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldReportTheServerOffsetAfterEachChunk()
    {
        await this.Start().Completion;
        this.Reports.Select(report => report.BytesTransferred).Should().Equal(ChunkSize, 2 * ChunkSize, PayloadSize);
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldIdentifyTheClientAndTraceEveryRequestTogether()
    {
        await this.Start().Completion;
        using (new AssertionScope())
        {
            this.Server.Requests.Should().OnlyContain(request => request.Headers.ContainsKey("X-Client-Info"));
            this.Server.Requests.Select(request => request.Headers["traceparent"].Split('-')[1]).Distinct().Should().ContainSingle("one upload is one trace");
        }
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldNotTraceTheRequests_GivenTracePropagationIsOff()
    {
        var bucket = this.BucketWith(options => options.TracePropagation = Supabase.Core.Http.TracePropagation.Disabled);
        await bucket.StartResumableUpload(Payload, ObjectPath, this.Options(), this.Quick).Completion;
        this.Server.Requests.Should().NotContain(request => request.Headers.ContainsKey("traceparent"));
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldNotTraceTheUploadUrl_GivenItIsOnAThirdPartyHost()
    {
        var storage = new Uri(this.Server.StorageUrl);
        this.Server.UploadUrlAuthority = $"http://uploads.example.net:{storage.Port}";
        var bucket = this.BucketWith(options => options.HttpUploadClient = new HttpClient(new ThirdPartyHostRoute("uploads.example.net", storage)));
        await bucket.StartResumableUpload(Payload, ObjectPath, this.Options(), this.Quick).Completion;
        using (new AssertionScope())
        {
            this.Server.Of("POST").Should().OnlyContain(request => request.Headers.ContainsKey("traceparent"), "the creation goes to the project's Storage URL");
            this.Server.Of("PATCH").Should().NotContain(request => request.Headers.ContainsKey("traceparent"),
                "a trace never reaches a third party, even at a URL the server returned");
        }
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldUseTheContentTypeOfTheExtension()
    {
        await this.Bucket.StartResumableUpload(Payload, "movie.mp4", this.Options(), this.Quick).Completion;
        this.MetadataSent()["contentType"].Should().Be("video/mp4");
    }

    private Dictionary<string, string> MetadataSent() =>
        this.Server.Of("POST").Single().Headers["Upload-Metadata"].Split(',')
            .Select(pair => pair.Split(' '))
            .ToDictionary(pair => pair[0], pair => Encoding.UTF8.GetString(Convert.FromBase64String(pair[1])));
}
