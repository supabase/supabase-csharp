using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Supabase.Core.Http;
using Supabase.Storage;
using Supabase.Storage.Exceptions;
using Supabase.Storage.FileBuckets.Common;
using Supabase.Storage.FileBuckets.ResumableUpload;
using FileOptions = Supabase.Storage.FileOptions;

namespace Storage.Tests.FileBuckets.ResumableUpload;

/// <summary>
/// Contract tests for the answers that end a resumable upload, and the error each one becomes.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ResumableUploadFailureContractTests : ResumableUploadContractFixture
{
    [TestMethod]
    [DataRow(409, "The resource already exists", FailureHint.Reason.AlreadyExists)]
    [DataRow(413, "Maximum size exceeded", FailureHint.Reason.EntityTooLarge)]
    [DataRow(400, "Invalid Upload-Metadata header", FailureHint.Reason.InvalidInput)]
    [DataRow(404, "Bucket not found", FailureHint.Reason.NotFound)]
    public async Task Completion_ShouldFailWithTheReasonOfTheStatus_GivenARejectedCreation(int status, string message, FailureHint.Reason reason)
    {
        this.Server.ReplyNext("POST", status, message);
        var thrown = await FailureOf(this.Start().Completion);
        using (new AssertionScope())
        {
            thrown.Should().BeOfType<SupabaseStorageException>().Which.Should().Match<SupabaseStorageException>(error => error.Reason == reason && error.StatusCode == status && error.Content == message && error.Message == message);
            this.Server.Requests.Select(request => request.Method).Should().Equal(new[] { "POST" }, "a rejected creation is not retried and not restarted");
        }
    }

    [TestMethod]
    public async Task Completion_ShouldFailWithTheTraceIdOfTheUpload_GivenARejectedChunk()
    {
        this.Server.ReplyNext("PATCH", 403, "forbidden");
        var thrown = await FailureOf(this.Start().Completion);
        thrown.GetTraceId().Should().Be(this.Server.Requests.Select(request => request.Headers["traceparent"].Split('-')[1]).Distinct().Single(),
            "the requests of one upload share a trace, which its error names (client.observability.trace_origination)");
    }

    [TestMethod]
    public async Task Completion_ShouldFailAsNotAuthorized_GivenARejectedSignature()
    {
        this.Server.ReplyNext("POST", 400, "Missing x-signature header");
        var signed = new UploadSignedUrl(new Uri($"{this.Server.StorageUrl}/object/upload/sign/{BucketId}/{ObjectPath}?token=abc"), "abc", ObjectPath);
        var thrown = await FailureOf(this.Start(new ResumableUploadOptions { SignedUrl = signed }).Completion);
        thrown.Should().BeOfType<SupabaseStorageException>().Which.Reason.Should().Be(FailureHint.Reason.NotAuthorized);
    }

    [TestMethod]
    public async Task Completion_ShouldKeepTheReasonUnknown_GivenTheSameAnswerWithoutASignedUrl()
    {
        this.Server.ReplyNext("POST", 400, "Missing x-signature header");
        var thrown = await FailureOf(this.Start().Completion);
        thrown.Should().BeOfType<SupabaseStorageException>().Which.Reason.Should().Be(FailureHint.Reason.Unknown);
    }

    [TestMethod]
    public async Task Completion_ShouldKeepTheInvalidInputReason_GivenASignedUrlAndABadMetadataHeader()
    {
        this.Server.ReplyNext("POST", 400, "Invalid Upload-Metadata header");
        var signed = new UploadSignedUrl(new Uri($"{this.Server.StorageUrl}/object/upload/sign/{BucketId}/{ObjectPath}?token=abc"), "abc", ObjectPath);
        var thrown = await FailureOf(this.Start(new ResumableUploadOptions { SignedUrl = signed }).Completion);
        thrown.Should().BeOfType<SupabaseStorageException>().Which.Reason.Should().Be(FailureHint.Reason.InvalidInput);
    }

    [TestMethod]
    public async Task Completion_ShouldFailWithTheStatus_GivenAChunkRejectedForGood()
    {
        this.Server.ReplyAt("PATCH", 1, 403, "denied");
        var thrown = await FailureOf(this.Start().Completion);
        using (new AssertionScope())
        {
            thrown.Should().BeOfType<SupabaseStorageException>().Which.StatusCode.Should().Be(403);
            this.Server.Of("PATCH").Should().ContainSingle("a rejection that is not temporary is not retried");
        }
    }

    [TestMethod]
    public async Task Completion_ShouldFailAsAlreadyExists_GivenAnotherWriterCreatedTheObject()
    {
        this.Server.ReplyAt("PATCH", 1, 409, "The resource already exists");
        var thrown = await FailureOf(this.Start().Completion);
        using (new AssertionScope())
        {
            thrown.Should().BeOfType<SupabaseStorageException>().Which.Reason.Should().Be(FailureHint.Reason.AlreadyExists);
            this.Server.Of("PATCH").Should().ContainSingle("a conflict on the object is not an offset mismatch");
        }
    }

    [TestMethod]
    public async Task Completion_ShouldFailWithTheTransportError_GivenTheServerIsUnreachable()
    {
        this.Server.Dispose();
        var thrown = await FailureOf(this.Start().Completion);
        thrown.Should().BeAssignableTo<HttpRequestException>();
    }

    [TestMethod]
    public async Task Completion_ShouldFail_GivenACreationWithoutALocation()
    {
        this.Server.ReplyNext("POST", 201);
        var thrown = await FailureOf(this.Start().Completion);
        thrown.Should().BeOfType<SupabaseStorageException>().Which.Message.Should().StartWith("The resumable upload failed").And.Contain("Location");
    }

    [TestMethod]
    public async Task Completion_ShouldFailWithTheCallbackError_GivenTheProgressCallbackThrows()
    {
        var progress = Substitute.For<IProgress<TransferProgress>>();
        progress.When(p => p.Report(Arg.Any<TransferProgress>())).Do(_ => throw new InvalidOperationException("the callback failed"));
        var upload = this.Start(options: new FileOptions { Progress = progress });
        using (new AssertionScope())
        {
            (await FailureOf(upload.Completion)).Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("the callback failed");
            upload.State.Should().Be(ResumableUploadState.Failed);
            this.Server.Of("PATCH").Should().ContainSingle("a callback failure is not a network failure");
        }
    }

    [TestMethod]
    public async Task State_ShouldBeCompleted_GivenTheObjectIsStored()
    {
        var upload = this.Start();
        await upload.Completion;
        upload.State.Should().Be(ResumableUploadState.Completed);
    }
}
