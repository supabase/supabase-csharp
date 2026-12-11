using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Storage.Tests.Support;
using Supabase.Storage;
using Supabase.TestSupport;
using Supabase.Storage.FileBuckets.Common;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using FileOptions = Supabase.Storage.FileOptions;

namespace Storage.Tests.FileBuckets.ProgressReporting;

/// <summary>
/// Contract tests for the progress an upload reports: single-request uploads, updates, signed uploads and the
/// resumable upload that predates the resumable capability.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class UploadTransferProgressContractTests
{
    private const string Bucket = "bucket";
    private const string ObjectRoute = "/storage/v1/object/bucket/a.bin";
    private const string RedirectedRoute = "/storage/v1/object/bucket/moved.bin";
    private const string SignedRoute = "/storage/v1/object/upload/sign/bucket/a.bin";
    private const string ResumablePath = "/storage/v1/upload/resumable";
    private const int PayloadSize = 10_000;
    private const int FirstBufferSize = 4096;
    private const string CallbackFailure = "the callback failed";

    private static readonly byte[] Payload = new byte[PayloadSize];

    private readonly List<TransferProgress> reports = new();
    private WireMockServer server = null!;
    private Client client = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        UploadMemoryCache.Clear();
        this.server = WireMockServer.Start();
        this.client = new Client($"{this.server.Url}/storage/v1", new Dictionary<string, string> { { "Authorization", "Bearer test-key" } });
        this.server.Given(Request.Create().UsingPost().WithPath(ObjectRoute, RedirectedRoute))
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("""{"Key":"bucket/a.bin"}"""));
        this.server.Given(Request.Create().UsingPut().WithPath(SignedRoute, ObjectRoute))
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("""{"Key":"bucket/a.bin"}"""));
    }

    [TestCleanup]
    public void TestCleanup()
    {
        this.server.Stop();
        UploadMemoryCache.Clear();
    }

    [TestMethod]
    public async Task Upload_ShouldReportTheBytesSentAfterEachBuffer_GivenBytes()
    {
        await this.client.From(Bucket).Upload(Payload, "a.bin", this.Options());
        this.reports.Should().Equal(
            new[] { FirstBufferSize, FirstBufferSize * 2, PayloadSize }.Select(sent => Report(sent, PayloadSize)),
            "each report counts the bytes handed to the HTTP stack, ends at the total, and the total is the body length");
    }

    [TestMethod]
    public async Task Upload_ShouldReportTheBytesSentAfterEachBuffer_GivenAFile()
    {
        var path = Path.GetTempFileName();
        await File.WriteAllBytesAsync(path, Payload);
        await this.client.From(Bucket).Upload(path, "a.bin", this.Options());
        File.Delete(path);
        this.reports.Should().Equal(
            new[] { FirstBufferSize, FirstBufferSize * 2, PayloadSize }.Select(sent => Report(sent, PayloadSize)),
            "the total of a file is its size");
    }

    [TestMethod]
    public async Task Update_ShouldReportTheBytesSent_GivenBytes()
    {
        await this.client.From(Bucket).UpdateAsync(Payload, "a.bin", this.Options());
        this.reports.Last().Should().Be(Report(PayloadSize, PayloadSize));
    }

    [TestMethod]
    public async Task Update_ShouldReportTheBytesSent_GivenAFile()
    {
        var path = Path.GetTempFileName();
        await File.WriteAllBytesAsync(path, Payload);
        await this.client.From(Bucket).UpdateAsync(path, "a.bin", this.Options());
        File.Delete(path);
        this.reports.Last().Should().Be(Report(PayloadSize, PayloadSize));
    }

    [TestMethod]
    public async Task UploadToSignedUrl_ShouldReportTheBytesSent_GivenBytes()
    {
        await this.client.From(Bucket).UploadToSignedUrlAsync(Payload, this.SignedUrl(), this.Options());
        this.reports.Last().Should().Be(Report(PayloadSize, PayloadSize));
    }

    [TestMethod]
    public async Task UploadToSignedUrl_ShouldReportTheBytesSent_GivenAFile()
    {
        var path = Path.GetTempFileName();
        await File.WriteAllBytesAsync(path, Payload);
        await this.client.From(Bucket).UploadToSignedUrlAsync(path, this.SignedUrl(), this.Options());
        File.Delete(path);
        this.reports.Last().Should().Be(Report(PayloadSize, PayloadSize));
    }

    [TestMethod]
    public async Task Upload_ShouldReportOnceWithZeroBytes_GivenAnEmptyBody()
    {
        await this.client.From(Bucket).Upload(Array.Empty<byte>(), "a.bin", this.Options());
        this.reports.Should().Equal(new[] { Report(0, 0) }, "a zero-byte body gets exactly one report");
    }

    [TestMethod]
    public async Task Upload_ShouldReportZeroBeforeSendingTheBodyAgain_GivenARedirectThatRepeatsIt()
    {
        this.server.Reset();
        this.server.Given(Request.Create().UsingPost().WithPath(ObjectRoute))
            .RespondWith(Response.Create().WithStatusCode(HttpStatusCode.TemporaryRedirect).WithHeader("Location", $"{this.server.Url}{RedirectedRoute}"));
        this.server.Given(Request.Create().UsingPost().WithPath(RedirectedRoute))
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("""{"Key":"bucket/a.bin"}"""));
        await this.client.From(Bucket).Upload(Payload, "a.bin", this.Options());
        this.reports.Select(report => report.BytesTransferred).Should().Equal(
            new long[] { FirstBufferSize, FirstBufferSize * 2, PayloadSize, 0, FirstBufferSize, FirstBufferSize * 2, PayloadSize },
            "the repeated request counts from zero, and the caller sees the count go down instead of a count that passes the total");
    }

    [TestMethod]
    public async Task Upload_ShouldStopReporting_GivenTheServerAnswersBeforeTheBodyIsSent()
    {
        var answeringEarly = new AnswerBeforeReadingTheBodyHandler();
        var storage = new Client($"{this.server.Url}/storage/v1", new ClientOptions { HttpUploadClient = new HttpClient(answeringEarly) },
            new Dictionary<string, string> { { "Authorization", "Bearer test-key" } });
        await storage.From(Bucket).Upload(Payload, "a.bin", this.Options());
        var atReturn = this.reports.Count;
        await answeringEarly.SentContent!.CopyToAsync(Stream.Null);
        this.reports.Should().HaveCount(atReturn, "the callback never runs after the upload has returned");
    }

    [TestMethod]
    public void Upload_ShouldComplete_GivenACallerBlockingOnItAndBytes() =>
        BlockingCaller.Completes(() => this.client.From(Bucket).Upload(Payload, "a.bin", this.Options()))
            .Should().BeTrue("an upload never resumes on the caller's synchronization context");

    [TestMethod]
    public async Task Upload_ShouldFail_GivenTheCallbackThrows()
    {
        var progress = Substitute.For<IProgress<TransferProgress>>();
        progress.When(p => p.Report(Arg.Any<TransferProgress>())).Do(_ => throw new InvalidOperationException(CallbackFailure));
        var options = new FileOptions { Progress = progress };
        var act = () => this.client.From(Bucket).Upload(Payload, "a.bin", options);
        (await act.Should().ThrowAsync<Exception>()).Which.ToString().Should().Contain(CallbackFailure, "an exception thrown by the callback stops the upload");
    }

#pragma warning disable CS0618
    [TestMethod]
    public async Task UploadOrResume_ShouldReportTheServerOffsetAfterEachChunk_GivenBytes()
    {
        this.StubTus();
        await this.client.From(Bucket).UploadOrResume(Payload, "a.bin", this.Options());
        this.reports.Should().Equal(new[] { Report(PayloadSize, PayloadSize) }, "a resumable upload counts the server-confirmed offset");
    }
#pragma warning restore CS0618

#pragma warning disable CS0618
    [TestMethod]
    public async Task UploadOrResume_ShouldReportOnceWithZeroBytes_GivenAnEmptyBody()
    {
        this.StubTus();
        await this.client.From(Bucket).UploadOrResume(Array.Empty<byte>(), "a.bin", this.Options());
        this.reports.Should().Equal(new[] { Report(0, 0) }, "a zero-byte body gets exactly one report");
    }
#pragma warning restore CS0618

#pragma warning disable CS0618
    [TestMethod]
    public async Task UploadOrResume_ShouldReportTheServerOffsetAfterEachChunk_GivenAFile()
    {
        this.StubTus();
        var path = Path.GetTempFileName();
        await File.WriteAllBytesAsync(path, Payload);
        await this.client.From(Bucket).UploadOrResume(path, "a.bin", this.Options());
        File.Delete(path);
        this.reports.Should().Equal(new[] { Report(PayloadSize, PayloadSize) });
    }
#pragma warning restore CS0618

    private FileOptions Options() => new() { Progress = ProgressRecording.Into(this.reports) };

    private UploadSignedUrl SignedUrl() => new(new Uri($"{this.server.Url}{SignedRoute}?token=abc"), "abc", "a.bin");

    private static TransferProgress Report(long sent, long total) => new() { BytesTransferred = sent, TotalBytes = total };

    private void StubTus()
    {
        var length = PayloadSize.ToString();
        this.server.Given(Request.Create().UsingPost().WithPath(ResumablePath))
            .RespondWith(Response.Create().WithStatusCode(201)
                .WithHeader("Location", $"{this.server.Url}{ResumablePath}/session")
                .WithHeader("Tus-Resumable", "1.0.0"));
        this.server.Given(Request.Create().UsingHead())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Tus-Resumable", "1.0.0")
                .WithHeader("Upload-Offset", "0").WithHeader("Upload-Length", length));
        this.server.Given(Request.Create().UsingPatch())
            .RespondWith(Response.Create().WithStatusCode(204).WithHeader("Tus-Resumable", "1.0.0").WithHeader("Upload-Offset", length));
    }

    private sealed class AnswerBeforeReadingTheBodyHandler : HttpMessageHandler
    {
        public HttpContent? SentContent { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.SentContent = request.Content;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
