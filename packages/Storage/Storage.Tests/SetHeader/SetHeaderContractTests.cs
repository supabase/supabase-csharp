using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Supabase.Storage;
using WireMock;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using File = System.IO.File;
using FileOptions = Supabase.Storage.FileOptions;

namespace Storage.Tests.SetHeader;

/// <summary>
/// The headers a request carries after <see cref="Client.SetHeader"/> or <see cref="StorageFileApi.SetHeader"/>: a set
/// header replaces one of the same name from the constructor, <see cref="StorageBucketApi.GetHeaders"/> or the client,
/// whatever its case, and wins over <see cref="ClientOptions.RetrieveAccessToken"/>; an upload's own headers still win
/// over it; file operations opened before the call keep their headers; a file API's header stays on that file API.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class SetHeaderContractTests
{
    private const string Bucket = "bucket";
    private const string ResumablePath = "/storage/v1/upload/resumable";
    private const string TraceHeader = "x-trace-id";
    private const string SetBearer = "Bearer set-token";
    private const string RetrievedBearer = "Bearer retrieved-token";

    private static readonly byte[] Payload = [0x1, 0x2, 0x3];

    private WireMockServer server = null!;
    private Client client = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        UploadMemoryCache.Clear();
        this.server = WireMockServer.Start();
        this.StubStorage();
        this.client = this.ClientWith(new ClientOptions { MaxAttempts = 1 });
    }

    [TestCleanup]
    public void TestCleanup()
    {
        this.server.Stop();
        UploadMemoryCache.Clear();
    }

    [TestMethod]
    public async Task ListBuckets_ShouldSendTheSetHeader()
    {
        await this.client.SetHeader(TraceHeader, "trace-1").ListBucketsAsync();
        this.HeaderOf("GET", TraceHeader).Should().Equal("trace-1");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldSendOnlyTheSetValue_GivenConstructorHeaderInAnotherCase()
    {
        await this.client.SetHeader("authorization", SetBearer).ListBucketsAsync();
        this.HeaderOf("GET", "Authorization").Should().Equal([SetBearer], "header names are case-insensitive, so the set header replaces the constructor's");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldSendTheSetValue_GivenGetHeadersReturnsTheSameHeader()
    {
        this.client.GetHeaders = () => new Dictionary<string, string> { { TraceHeader, "from-get-headers" } };
        await this.client.SetHeader(TraceHeader, "trace-1").ListBucketsAsync();
        this.HeaderOf("GET", TraceHeader).Should().Equal(["trace-1"], "a set header wins over the headers the umbrella client supplies");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldSendTheLastValue_GivenSetTwiceInAnotherCase()
    {
        await this.client.SetHeader("X-Trace-Id", "trace-1").SetHeader(TraceHeader, "trace-2").ListBucketsAsync();
        this.HeaderOf("GET", TraceHeader).Should().Equal("trace-2");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldSendTheSetAuthorization_GivenRetrieveAccessToken()
    {
        await this.ClientRetrievingAToken().SetHeader("Authorization", SetBearer).ListBucketsAsync();
        this.HeaderOf("GET", "Authorization").Should().Equal([SetBearer], "an Authorization header set by the caller is explicit and wins over the retrieved token");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldSendTheRetrievedToken_GivenAnotherHeaderSet()
    {
        await this.ClientRetrievingAToken().SetHeader(TraceHeader, "trace-1").ListBucketsAsync();
        this.HeaderOf("GET", "Authorization").Should().Equal(RetrievedBearer);
    }

    [TestMethod]
    public async Task ListBuckets_ShouldNotSendTheHeader_GivenSetOnAFileApi()
    {
        this.client.From(Bucket).SetHeader(TraceHeader, "trace-1");
        await this.client.ListBucketsAsync();
        this.HeaderOf("GET", TraceHeader).Should().BeEmpty("a file API's header stays on that file API");
    }

    [TestMethod]
    public async Task ListAnalyticsBuckets_ShouldSendTheSetHeader_GivenAnalyticsOpenedBeforeTheCall()
    {
        var analytics = this.client.Analytics;
        this.client.SetHeader(TraceHeader, "trace-1");
        await analytics.ListBucketsAsync();
        this.HeaderOf("GET", TraceHeader).Should().Equal(["trace-1"], "analytics operations read the client's headers on every request");
    }

    [TestMethod]
    public async Task List_ShouldSendTheClientHeader_GivenFileApiOpenedAfterTheCall()
    {
        await this.client.SetHeader(TraceHeader, "trace-1").From(Bucket).ListAsync();
        this.HeaderOf("POST", TraceHeader).Should().Equal("trace-1");
    }

    [TestMethod]
    public async Task List_ShouldNotSendTheClientHeader_GivenFileApiOpenedBeforeTheCall()
    {
        var files = this.client.From(Bucket);
        this.client.SetHeader(TraceHeader, "trace-1");
        await files.ListAsync();
        this.HeaderOf("POST", TraceHeader).Should().BeEmpty("file operations opened before the call keep the headers they had");
    }

    [TestMethod]
    public async Task List_ShouldSendTheFileApiHeader()
    {
        await this.client.From(Bucket).SetHeader(TraceHeader, "trace-1").ListAsync();
        this.HeaderOf("POST", TraceHeader).Should().Equal("trace-1");
    }

    [TestMethod]
    public async Task List_ShouldNotSendTheHeader_GivenSetOnAnotherFileApi()
    {
        this.client.From(Bucket).SetHeader(TraceHeader, "trace-1");
        await this.client.From(Bucket).ListAsync();
        this.HeaderOf("POST", TraceHeader).Should().BeEmpty("each file API keeps its own headers");
    }

    [TestMethod]
    public async Task List_ShouldSendTheSetAuthorization_GivenFileApiSetItAndRetrieveAccessToken()
    {
        await this.ClientRetrievingAToken().From(Bucket).SetHeader("Authorization", SetBearer).ListAsync();
        this.HeaderOf("POST", "Authorization").Should().Equal(SetBearer);
    }

    [TestMethod]
    public async Task Upload_ShouldSendTheFileApiHeader_GivenBytes()
    {
        await this.client.From(Bucket).SetHeader(TraceHeader, "trace-1").Upload(Payload, "a.bin");
        this.HeaderOf("POST", TraceHeader).Should().Equal("trace-1");
    }

    [TestMethod]
    public async Task Upload_ShouldSendTheFileApiValueOnce_GivenClientSetTheHeaderInAnotherCase()
    {
        await this.client.SetHeader("X-Trace-Id", "client").From(Bucket).SetHeader(TraceHeader, "file").Upload(Payload, "a.bin");
        this.HeaderOf("POST", TraceHeader).Should().Equal(["file"], "the file API's header replaces the client's of the same name");
    }

    [TestMethod]
    public async Task Upload_ShouldSendTheFileOptionsHeader_GivenTheSameHeaderSet()
    {
        var options = new FileOptions { Headers = new Dictionary<string, string> { { TraceHeader, "upload" } } };
        await this.client.From(Bucket).SetHeader(TraceHeader, "trace-1").Upload(Payload, "a.bin", options);
        this.HeaderOf("POST", TraceHeader).Should().Equal(["upload"], "the headers of one upload win over the set ones");
    }

    [TestMethod]
    public async Task Upload_ShouldSendTheSetAuthorization_GivenClientSetItAndRetrieveAccessToken()
    {
        await this.ClientRetrievingAToken().SetHeader("Authorization", SetBearer).From(Bucket).Upload(Payload, "a.bin");
        this.HeaderOf("POST", "Authorization").Should().Equal(SetBearer);
    }

    [TestMethod]
    public async Task UploadToSignedUrl_ShouldSendTheSignedUrlToken_GivenAuthorizationSet()
    {
        await this.client.From(Bucket).SetHeader("Authorization", SetBearer).UploadToSignedUrlAsync(Payload, this.SignedUploadUrl());
        this.HeaderOf("PUT", "Authorization").Should().Equal(["Bearer signed-token"], "a signed upload URL authorizes with its own token");
    }

    [TestMethod]
    public async Task UploadToSignedUrl_ShouldSendTheFileApiHeader_GivenBytes()
    {
        await this.client.From(Bucket).SetHeader(TraceHeader, "trace-1").UploadToSignedUrlAsync(Payload, this.SignedUploadUrl());
        this.HeaderOf("PUT", TraceHeader).Should().Equal("trace-1");
    }

    [TestMethod]
    public async Task UploadToSignedUrl_ShouldSendTheFileApiHeader_GivenLocalFile()
    {
        var localPath = Path.GetTempFileName();
        try
        {
            await this.client.From(Bucket).SetHeader(TraceHeader, "trace-1").UploadToSignedUrlAsync(localPath, this.SignedUploadUrl());
            this.HeaderOf("PUT", TraceHeader).Should().Equal("trace-1");
        }
        finally
        {
            File.Delete(localPath);
        }
    }

#pragma warning disable CS0618
    [TestMethod]
    public async Task UploadOrResume_ShouldSendTheFileApiHeader()
    {
        await this.client.From(Bucket).SetHeader(TraceHeader, "trace-1").UploadOrResume(Payload, "a.bin", new FileOptions());
        this.HeaderOf("POST", TraceHeader).Should().Equal("trace-1");
    }
#pragma warning restore CS0618

    private UploadSignedUrl SignedUploadUrl() =>
        new(new Uri($"{this.server.Url}/storage/v1/object/upload/sign/{Bucket}/a.bin?token=signed-token"), "signed-token", "a.bin");

    private Client ClientRetrievingAToken()
    {
        var retrieveAccessToken = Substitute.For<Func<CancellationToken, Task<string?>>>();
        retrieveAccessToken(Arg.Any<CancellationToken>()).Returns("retrieved-token");
        return this.ClientWith(new ClientOptions { MaxAttempts = 1, RetrieveAccessToken = retrieveAccessToken });
    }

    private Client ClientWith(ClientOptions options) =>
        new($"{this.server.Url}/storage/v1", options, new Dictionary<string, string> { { "Authorization", "Bearer constructor-key" } });

    private IEnumerable<string> HeaderOf(string method, string name) =>
        Values(this.server.LogEntries.Should().ContainSingle(entry => entry.RequestMessage!.Method == method).Which.RequestMessage!, name);

    private static IEnumerable<string> Values(IRequestMessage request, string name) =>
        request.Headers!.Where(header => string.Equals(header.Key, name, StringComparison.OrdinalIgnoreCase)).SelectMany(header => header.Value);

    private void StubStorage()
    {
        var length = Payload.Length.ToString(CultureInfo.InvariantCulture);
        this.server.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("[]"));
        this.server.Given(Request.Create().WithPath($"/storage/v1/object/list/{Bucket}").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("[]"));
        this.server.Given(Request.Create().WithPath($"/storage/v1/object/{Bucket}/a.bin").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("{\"Key\":\"x\"}"));
        this.server.Given(Request.Create().WithPath($"/storage/v1/object/upload/sign/{Bucket}/a.bin").UsingPut())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("{\"Key\":\"x\"}"));
        this.server.Given(Request.Create().WithPath(ResumablePath).UsingPost())
            .RespondWith(Response.Create().WithStatusCode(201)
                .WithHeader("Location", $"{this.server.Url}{ResumablePath}/new-session")
                .WithHeader("Tus-Resumable", "1.0.0")
                .WithHeader("Upload-Offset", "0"));
        this.server.Given(Request.Create().UsingHead())
            .RespondWith(Response.Create().WithStatusCode(200)
                .WithHeader("Tus-Resumable", "1.0.0")
                .WithHeader("Upload-Offset", "0")
                .WithHeader("Upload-Length", length));
        this.server.Given(Request.Create().UsingPatch())
            .RespondWith(Response.Create().WithStatusCode(204)
                .WithHeader("Tus-Resumable", "1.0.0")
                .WithHeader("Upload-Offset", length));
    }
}
