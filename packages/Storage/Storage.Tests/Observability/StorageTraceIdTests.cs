using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Core.Http;
using Supabase.Storage;
using Supabase.Storage.Exceptions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using FileOptions = Supabase.Storage.FileOptions;

namespace Storage.Tests.Observability;

/// <summary>
/// The exception of a failed Storage request (bucket and object calls, direct and resumable uploads, downloads) carries the
/// trace id of the <c>traceparent</c> it was sent with, also when no response arrived, and the upload URL a server returns
/// gets trace context only on a Supabase host (client.observability.trace_origination).
/// </summary>
[TestClass]
[TestCategory("Contract")]
[DoNotParallelize]
public class StorageTraceIdTests
{
    private const string Bucket = "bucket";
    private const string ResumablePath = "/storage/v1/upload/resumable";
    private const string ThirdPartyHost = "uploads.example.net";
    private const string TraceIdFormat = "^[0-9a-f]{32}$";
    private const string Rejection = "{\"statusCode\":\"400\",\"error\":\"InvalidRequest\",\"message\":\"rejected\"}";

    private static readonly byte[] Payload = [0x1, 0x2, 0x3];

    private WireMockServer server = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        Activity.Current = null;
        UploadMemoryCache.Clear();
        this.server = WireMockServer.Start();
    }

    [TestCleanup]
    public void TestCleanup()
    {
        this.server.Stop();
        UploadMemoryCache.Clear();
    }

    [TestMethod]
    public async Task ListBuckets_ShouldThrowWithTheSentTraceId_GivenTheServiceRejectsTheRequest()
    {
        this.RespondWith(Response.Create().WithStatusCode(400).WithBody(Rejection));
        (await FailureOf<SupabaseStorageException>(() => this.Client().ListBucketsAsync())).TraceId.Should().Be(this.SentTraceId(),
            "the error names the trace of the request that failed");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldThrowWithTheSentTraceId_GivenTheBodyCannotBeRead()
    {
        this.RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "text/html").WithBody("<html>proxy</html>"));
        (await FailureOf<SupabaseStorageException>(() => this.Client().ListBucketsAsync())).TraceId.Should().Be(this.SentTraceId(),
            "a reply the SDK cannot read fails the request too");
    }

    [TestMethod]
    public async Task Upload_ShouldThrowWithTheSentTraceId_GivenTheServiceRejectsTheRequest()
    {
        this.RespondWith(Response.Create().WithStatusCode(400).WithBody(Rejection));
        (await FailureOf<SupabaseStorageException>(() => this.Client().From(Bucket).Upload(Payload, "a.bin"))).TraceId.Should().Be(this.SentTraceId());
    }

    [TestMethod]
    public async Task Download_ShouldThrowWithTheSentTraceId_GivenTheServiceRejectsTheRequest()
    {
        this.RespondWith(Response.Create().WithStatusCode(400).WithBody(Rejection));
        (await FailureOf<SupabaseStorageException>(() => this.Client().From(Bucket).Download("a.bin", (EventHandler<float>?) null))).TraceId
            .Should().Be(this.SentTraceId());
    }

    [TestMethod]
    public async Task DownloadStream_ShouldThrowWithTheSentTraceId_GivenTheServiceRejectsTheRequest()
    {
        this.RespondWith(Response.Create().WithStatusCode(400).WithBody(Rejection));
        (await FailureOf<SupabaseStorageException>(() => this.Client().From(Bucket).DownloadStreamAsync("a.bin"))).TraceId.Should().Be(this.SentTraceId());
    }

    [TestMethod]
    public async Task UploadOrResume_ShouldThrowWithTheSentTraceId_GivenTheServiceRejectsTheCreation()
    {
        this.RespondWith(Response.Create().WithStatusCode(400).WithBody(Rejection));
        (await FailureOf<SupabaseStorageException>(() => this.UploadOrResume(this.Client()))).TraceId.Should().Be(this.SentTraceId());
    }

    [TestMethod]
    public async Task UploadOrResume_ShouldThrowWithTheSentTraceId_GivenTheServiceRejectsAChunk()
    {
        this.CreateUploadsAt(this.server.Url!);
        this.server.Given(Request.Create().UsingPatch()).RespondWith(Response.Create().WithStatusCode(400).WithBody(Rejection));
        var failure = await FailureOf<SupabaseStorageException>(() => this.UploadOrResume(this.Client()));
        failure.TraceId.Should().Be(this.SentTraceIds().Distinct().Single(), "the requests of one upload share a trace, which the error names");
    }

    [TestMethod]
    public async Task UploadOrResume_ShouldThrowWithTheSentTraceId_GivenTheCreationAnswerHasNoLocation()
    {
        this.server.Given(Request.Create().WithPath(ResumablePath).UsingPost())
            .RespondWith(Response.Create().WithStatusCode(201).WithHeader("Tus-Resumable", "1.0.0"));
        (await FailureOf<SupabaseStorageException>(() => this.UploadOrResume(this.Client()))).TraceId.Should().Be(this.SentTraceId());
    }

    [TestMethod]
    public async Task UploadOrResume_ShouldSendNoTraceContextToTheUploadUrl_GivenItIsOnAThirdPartyHost()
    {
        this.CreateUploadsAt($"http://{ThirdPartyHost}:{this.server.Port}");
        this.server.Given(Request.Create().UsingPatch()).RespondWith(Response.Create().WithStatusCode(204)
            .WithHeader("Tus-Resumable", "1.0.0").WithHeader("Upload-Offset", Payload.Length.ToString(CultureInfo.InvariantCulture)));
        await this.UploadOrResume(this.Client(new HttpClient(new ThirdPartyHostRoute(ThirdPartyHost, new Uri(this.server.Url!)))));
        using (new AssertionScope())
        {
            this.TraceParentsSentWith("POST").Should().ContainSingle("the creation goes to the project's Storage URL");
            this.TraceParentsSentWith("HEAD").Concat(this.TraceParentsSentWith("PATCH")).Should().BeEmpty(
                "a trace never reaches a third party, even at a URL the server returned");
        }
    }

    [TestMethod]
    [DataRow("ListBuckets")]
    [DataRow("Upload")]
    [DataRow("Download")]
    [DataRow("DownloadStream")]
    [DataRow("UploadOrResume")]
    public async Task Storage_ShouldThrowWithATraceId_GivenNoResponseArrived(string operation)
    {
        var client = this.Client();
        this.server.Stop();
        (await FailureOf<Exception>(() => Run(client, operation))).GetTraceId().Should().MatchRegex(TraceIdFormat,
            "the error of a request that got no response still names its trace");
    }

    [TestMethod]
    [DataRow("Download", HttpStatusCode.OK)]
    [DataRow("DownloadStream", HttpStatusCode.BadRequest)]
    public async Task Download_ShouldThrowWithATraceId_GivenTheBodyBreaksOff(string operation, HttpStatusCode status)
    {
        var client = this.Client(new HttpClient(new BodyBreaksOff(status)));
        (await FailureOf<Exception>(() => Run(client, operation))).GetTraceId().Should().MatchRegex(TraceIdFormat,
            "a response that breaks off after its headers still names its trace");
    }

    [TestMethod]
    public async Task Upload_ShouldThrowWithoutATraceId_GivenTheRequestCarriedNoTraceParent()
    {
        this.RespondWith(Response.Create().WithStatusCode(400).WithBody(Rejection));
        var client = this.Client(propagation: TracePropagation.ForwardOnly);
        (await FailureOf<SupabaseStorageException>(() => client.From(Bucket).Upload(Payload, "a.bin"))).TraceId.Should().BeNull(
            "a request sent without a traceparent has no trace id to report");
    }

    private Client Client(HttpClient? http = null, TracePropagation propagation = TracePropagation.Enabled)
    {
        http ??= new HttpClient();
        return new($"{this.server.Url}/storage/v1",
            new ClientOptions { MaxAttempts = 1, TracePropagation = propagation, HttpRequestClient = http, HttpUploadClient = http, HttpDownloadClient = http },
            new Dictionary<string, string>());
    }

    private Task UploadOrResume(Client client) => client.From(Bucket).UploadOrResume(Payload, "a.bin", new FileOptions());

    private Task Run(Client client, string operation) => operation switch
    {
        "ListBuckets" => client.ListBucketsAsync(),
        "Upload" => client.From(Bucket).Upload(Payload, "a.bin"),
        "Download" => client.From(Bucket).Download("a.bin", (EventHandler<float>?) null),
        "DownloadStream" => client.From(Bucket).DownloadStreamAsync("a.bin"),
        _ => this.UploadOrResume(client),
    };

    private void RespondWith(IResponseBuilder response) => this.server.Given(Request.Create().UsingAnyMethod()).RespondWith(response);

    private void CreateUploadsAt(string baseUrl)
    {
        this.server.Given(Request.Create().WithPath(ResumablePath).UsingPost())
            .RespondWith(Response.Create().WithStatusCode(201)
                .WithHeader("Location", $"{baseUrl}{ResumablePath}/session")
                .WithHeader("Tus-Resumable", "1.0.0")
                .WithHeader("Upload-Offset", "0"));
        this.server.Given(Request.Create().UsingHead())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithHeader("Tus-Resumable", "1.0.0")
                .WithHeader("Upload-Offset", "0")
                .WithHeader("Upload-Length", Payload.Length.ToString(CultureInfo.InvariantCulture)));
    }

    private IEnumerable<string> TraceParentsSentWith(string method) => this.server.LogEntries
        .Where(entry => entry.RequestMessage!.Method == method)
        .SelectMany(entry => entry.RequestMessage!.Headers!.TryGetValue("traceparent", out var values) ? values : []);

    private IEnumerable<string> SentTraceIds() =>
        this.server.LogEntries.Select(entry => entry.RequestMessage!.Headers!["traceparent"].Single().Split('-')[1]);

    private string SentTraceId() => this.SentTraceIds().Single();

    private static async Task<TException> FailureOf<TException>(Func<Task> call) where TException : Exception =>
        (await call.Should().ThrowAsync<TException>()).Which;

    private sealed class BodyBreaksOff(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { RequestMessage = request, Content = new BrokenBody() });
    }

    private sealed class BrokenBody : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            throw new IOException("connection reset");

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
