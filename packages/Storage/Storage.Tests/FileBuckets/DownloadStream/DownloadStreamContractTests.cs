using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;
using Supabase.Storage.FileBuckets.Common;
using Supabase.Storage.Exceptions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Storage.Tests.FileBuckets.DownloadStream;

/// <summary>
/// Contract tests for <c>DownloadStreamAsync</c> and the <c>FileDownload</c> it returns.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class DownloadStreamContractTests
{
    private const string Bucket = "videos";
    private const string ObjectPath = "movies/trailer.mp4";
    private const string ObjectRoute = "/storage/v1/object/videos/movies/trailer.mp4";
    private const string Authorization = "Bearer service-role-key";
    private const string Body = "streamed-body";
    private const string ETag = "\"version-1\"";
    private const string ContentRange = "bytes 0-12/100";
    private static readonly byte[] Payload = Encoding.UTF8.GetBytes(Body);

    private WireMockServer server = null!;
    private Client client = null!;
    private string directory = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        this.server = WireMockServer.Start();
        this.client = new Client($"{this.server.Url}/storage/v1", new Dictionary<string, string> { { "Authorization", Authorization } });
        this.directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())).FullName;
    }

    [TestCleanup]
    public void TestCleanup()
    {
        this.server.Stop();
        Directory.Delete(this.directory, true);
    }

    [TestMethod]
    public async Task DownloadStreamAsync_ShouldExposeTheStatusHeadersAndBody_GivenPartialContent()
    {
        this.server.Given(Request.Create().WithPath(ObjectRoute).WithHeader("Authorization", Authorization).UsingGet())
            .RespondWith(Response.Create().WithStatusCode(HttpStatusCode.PartialContent)
                .WithHeader("ETag", ETag).WithHeader("Content-Range", ContentRange).WithBody(Payload));
        using var download = await this.client.From(Bucket).DownloadStreamAsync(ObjectPath);
        using var reader = new StreamReader(download.Content);
        using (new AssertionScope())
        {
            download.StatusCode.Should().Be(HttpStatusCode.PartialContent, "206 is a success like any other 2xx status");
            download.Headers.ETag!.Tag.Should().Be(ETag);
            download.ContentHeaders.ContentRange!.ToString().Should().Be(ContentRange);
            (await reader.ReadToEndAsync()).Should().Be(Body);
        }
    }

    [TestMethod]
    public async Task DownloadStreamAsync_ShouldThrowTheEnvelopeError_GivenAnErrorEnvelope()
    {
        this.server.Given(Request.Create().WithPath(ObjectRoute).UsingGet())
            .RespondWith(Response.Create().WithStatusCode(HttpStatusCode.BadRequest).WithHeader("Content-Type", "application/json")
                .WithBody("""{"statusCode":"404","error":"not_found","message":"Object not found","code":"NoSuchKey"}"""));
        var thrown = (await FluentActions.Awaiting(() => this.client.From(Bucket).DownloadStreamAsync(ObjectPath))
            .Should().ThrowAsync<SupabaseStorageException>("the error is raised by the call, before a stream is returned")).Which;
        using (new AssertionScope())
        {
            thrown.StatusCode.Should().Be((int) HttpStatusCode.NotFound, "the statusCode the service puts in its body wins over the transport status");
            thrown.Code.Should().Be("NoSuchKey");
            thrown.Message.Should().Be("Object not found");
        }
    }

    [TestMethod]
    public async Task DownloadStreamAsync_ShouldRequestTheRenderRoute_GivenTransformOptions()
    {
        this.server.Given(Request.Create().WithPath("/storage/v1/render/image/authenticated/videos/movies/trailer.mp4").WithParam("width", "100").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(HttpStatusCode.OK).WithBody(Payload));
        using var download = await this.client.From(Bucket).DownloadStreamAsync(ObjectPath, new DownloadRequestOptions { Transform = new TransformOptions { Width = 100 } });
        (await download.ReadAsBytesAsync()).Should().Equal(Payload);
    }

    [TestMethod]
    public async Task DownloadStreamAsync_ShouldNotSendTheRequest_GivenACancelledToken()
    {
        await FluentActions.Awaiting(() => this.client.From(Bucket).DownloadStreamAsync(ObjectPath, cancellationToken: new CancellationToken(true)))
            .Should().ThrowAsync<OperationCanceledException>();
        this.server.LogEntries.Should().BeEmpty("a cancelled call never reaches the service");
    }

    [TestMethod]
    public async Task ReadAsBytesAsync_ShouldReturnTheBody_GivenACapOfExactlyItsSize()
    {
        this.RespondWithPayload();
        using var download = await this.client.From(Bucket).DownloadStreamAsync(ObjectPath);
        (await download.ReadAsBytesAsync(Payload.Length)).Should().Equal(Payload);
    }

    [TestMethod]
    public async Task SaveAsync_ShouldCreateTheFile_GivenNoFileAtThePath()
    {
        var destination = Path.Combine(this.directory, "trailer.mp4");
        this.RespondWithPayload();
        using var download = await this.client.From(Bucket).DownloadStreamAsync(ObjectPath);
        await download.SaveAsync(destination);
        this.FilesInDirectory().Should().Equal(new Dictionary<string, string> { [destination] = Body });
    }

    [TestMethod]
    public async Task SaveAsync_ShouldReplaceTheFile_GivenAFileAtThePath()
    {
        var destination = Path.Combine(this.directory, "trailer.mp4");
        await File.WriteAllTextAsync(destination, "previous-body");
        this.RespondWithPayload();
        using var download = await this.client.From(Bucket).DownloadStreamAsync(ObjectPath);
        await download.SaveAsync(destination);
        this.FilesInDirectory().Should().Equal(new Dictionary<string, string> { [destination] = Body }, "no temporary file is left");
    }

    private void RespondWithPayload() =>
        this.server.Given(Request.Create().WithPath(ObjectRoute).UsingGet())
            .RespondWith(Response.Create().WithStatusCode(HttpStatusCode.OK).WithBody(Payload));

    private Dictionary<string, string> FilesInDirectory() =>
        Directory.GetFiles(this.directory).ToDictionary(file => file, File.ReadAllText);
}
