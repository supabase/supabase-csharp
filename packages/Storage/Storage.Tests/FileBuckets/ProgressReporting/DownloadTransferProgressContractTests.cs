using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Storage.Tests.Support;
using Supabase.Storage;
using Supabase.Storage.Exceptions;
using Supabase.Storage.FileBuckets.Common;

namespace Storage.Tests.FileBuckets.ProgressReporting;

/// <summary>
/// Contract tests for the progress a buffered download reports: private and public objects, a specific
/// version, and an object whose body is encoded or empty.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class DownloadTransferProgressContractTests
{
    private const int PayloadSize = 200_000;
    private const string CallbackFailure = "the callback failed";
    private const string VersionId = "v1";
    private const string Nonce = "n1";

    private static readonly byte[] Payload = new byte[PayloadSize];

    private readonly List<TransferProgress> reports = new();
    private RawHttpServer server = null!;
    private string directory = null!;

    [TestInitialize]
    public void TestInitialize() =>
        this.directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())).FullName;

    [TestCleanup]
    public void TestCleanup()
    {
        this.server?.Dispose();
        Directory.Delete(this.directory, true);
    }

    [TestMethod]
    public async Task DownloadAsync_ShouldReportTheBytesReceived_GivenAContentLength()
    {
        await this.ServeAndOpen(RawHttpServer.Serving(Payload)).DownloadAsync("a.bin", this.Options());
        this.ShouldHaveReportedTheWholeObject();
    }

    [TestMethod]
    public async Task DownloadAsync_ShouldDownloadTheTransformedImage_GivenATransform()
    {
        await this.ServeAndOpen(RawHttpServer.Serving(Payload)).DownloadAsync("a.bin", this.Options(new TransformOptions { Width = 100 }));
        using (new AssertionScope())
        {
            this.server.Requests.Should().ContainSingle().Which.Should().StartWith("GET /storage/v1/render/image/authenticated/bucket/a.bin?");
            this.ShouldHaveReportedTheWholeObject();
        }
    }

    [TestMethod]
    public async Task DownloadToFileAsync_ShouldReportTheBytesReceived_GivenAContentLength()
    {
        var path = Path.Combine(this.directory, "a.bin");
        await this.ServeAndOpen(RawHttpServer.Serving(Payload)).DownloadToFileAsync("a.bin", path, this.Options());
        using (new AssertionScope())
        {
            this.ShouldHaveReportedTheWholeObject();
            new FileInfo(path).Length.Should().Be(PayloadSize);
        }
    }

    [TestMethod]
    public async Task DownloadPublicAsync_ShouldReportTheBytesReceived_GivenAContentLength()
    {
        await this.ServeAndOpen(RawHttpServer.Serving(Payload)).DownloadPublicAsync("a.bin", this.Options());
        using (new AssertionScope())
        {
            this.server.Requests.Should().ContainSingle().Which.Should().StartWith("GET /storage/v1/object/public/bucket/a.bin ");
            this.ShouldHaveReportedTheWholeObject();
        }
    }

    [TestMethod]
    public async Task DownloadPublicToFileAsync_ShouldReportTheBytesReceived_GivenAContentLength()
    {
        await this.ServeAndOpen(RawHttpServer.Serving(Payload)).DownloadPublicToFileAsync("a.bin", Path.Combine(this.directory, "a.bin"), this.Options());
        this.ShouldHaveReportedTheWholeObject();
    }

    [TestMethod]
    public async Task DownloadSpecificVersionAsync_ShouldReportTheBytesReceived_GivenAVersionAndANonce()
    {
        var options = new DownloadRequestOptions { CacheNonce = Nonce, Progress = ProgressRecording.Into(this.reports) };
        await this.ServeAndOpen(RawHttpServer.Serving(Payload)).DownloadSpecificVersionAsync("a.bin", VersionId, options);
        using (new AssertionScope())
        {
            this.server.Requests.Should().ContainSingle().Which.Should().Contain($"versionId={VersionId}").And.Contain($"cacheNonce={Nonce}");
            this.ShouldHaveReportedTheWholeObject();
        }
    }

    [TestMethod]
    public async Task DownloadSpecificVersionAsync_ShouldThrowBeforeAnyRequest_GivenATransform()
    {
        var bucket = this.ServeAndOpen(RawHttpServer.Serving(Payload));
        var act = () => bucket.DownloadSpecificVersionAsync("a.bin", VersionId, this.Options(new TransformOptions { Width = 100 }));
        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentException>()).WithParameterName("options").And.Message.Should().Contain("image transformation");
            this.server.Requests.Should().BeEmpty("a version cannot be rendered, and the caller learns that before any request");
        }
    }

    [TestMethod]
    public async Task DownloadSpecificVersionAsync_ShouldThrowBeforeAnyRequest_GivenNoVersion()
    {
        var bucket = this.ServeAndOpen(RawHttpServer.Serving(Payload));
        var act = () => bucket.DownloadSpecificVersionAsync("a.bin", null!, new DownloadRequestOptions());
        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<ArgumentNullException>()).WithParameterName("versionId");
            this.server.Requests.Should().BeEmpty();
        }
    }

    [TestMethod]
    public async Task DownloadVersionAsync_ShouldDownloadTheVersionWithoutANonce_GivenNoOptions()
    {
#pragma warning disable CS0618
        var bytes = await this.ServeAndOpen(RawHttpServer.Serving(Payload)).DownloadVersionAsync("a.bin", VersionId);
#pragma warning restore CS0618
        using (new AssertionScope())
        {
            bytes.Should().HaveCount(PayloadSize);
            this.server.Requests.Should().ContainSingle().Which.Should().Contain($"versionId={VersionId}").And.NotContain("cacheNonce");
        }
    }

    [TestMethod]
    public async Task DownloadAsync_ShouldReportOnceWithZeroBytes_GivenAnEmptyBody()
    {
        await this.ServeAndOpen(RawHttpServer.Serving(Array.Empty<byte>())).DownloadAsync("a.bin", this.Options());
        this.reports.Should().Equal(new[] { new TransferProgress { BytesTransferred = 0, TotalBytes = 0 } }, "a zero-byte body gets exactly one report");
    }

    [TestMethod]
    public async Task DownloadAsync_ShouldReportAnUnknownTotal_GivenNoContentLength()
    {
        await this.ServeAndOpen(RawHttpServer.ServingWithoutLength(Payload)).DownloadAsync("a.bin", this.Options());
        using (new AssertionScope())
        {
            this.reports.Should().OnlyContain(report => report.TotalBytes == null);
            this.reports.Last().BytesTransferred.Should().Be(PayloadSize, "when the total is unknown the last report counts the bytes actually moved");
        }
    }

    [TestMethod]
    public async Task DownloadAsync_ShouldReportAnUnknownTotal_GivenAnEncodedBody()
    {
        var body = Gzip(Payload);
        await this.ServeAndOpen(RawHttpServer.Serving(body, "Content-Encoding: gzip")).DownloadAsync("a.bin", this.Options());
        using (new AssertionScope())
        {
            this.reports.Should().NotBeEmpty();
            this.reports.Should().OnlyContain(report => report.TotalBytes == null, "Content-Length counts encoded bytes while the caller receives decoded ones");
        }
    }

    [TestMethod]
    public async Task DownloadAsync_ShouldReportNothing_GivenAnErrorBody()
    {
        const string error = """{"statusCode":"404","error":"not_found","message":"Object not found"}""";
        var bucket = this.ServeAndOpen(RawHttpServer.Answering($"HTTP/1.1 400 Bad Request\r\nContent-Type: application/json\r\nContent-Length: {error.Length}\r\n\r\n{error}"));
        var act = () => bucket.DownloadAsync("a.bin", this.Options());
        await act.Should().ThrowAsync<SupabaseStorageException>();
        this.reports.Should().BeEmpty("an error body is not a transfer");
    }

    [TestMethod]
    public async Task DownloadAsync_ShouldFail_GivenTheCallbackThrows()
    {
        var progress = Substitute.For<IProgress<TransferProgress>>();
        progress.When(p => p.Report(Arg.Any<TransferProgress>())).Do(_ => throw new InvalidOperationException(CallbackFailure));
        var bucket = this.ServeAndOpen(RawHttpServer.Serving(Payload));
        var act = () => bucket.DownloadAsync("a.bin", new DownloadRequestOptions { Progress = progress });
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage(CallbackFailure);
    }

    [TestMethod]
    public async Task DownloadAsync_ShouldDownloadWithoutAProgressCallback_GivenNone()
    {
        var bytes = await this.ServeAndOpen(RawHttpServer.Serving(Payload)).DownloadAsync("a.bin", new DownloadRequestOptions());
        bytes.Should().HaveCount(PayloadSize);
    }

    [TestMethod]
    public async Task DownloadAsync_ShouldDownloadTheObject_GivenNoOptions()
    {
        var bytes = await this.ServeAndOpen(RawHttpServer.Serving(Payload)).DownloadAsync("a.bin");
        bytes.Should().HaveCount(PayloadSize);
    }

    [TestMethod]
    public async Task DownloadToFileAsync_ShouldSaveTheObject_GivenNoOptions()
    {
        var path = Path.Combine(this.directory, "a.bin");
        await this.ServeAndOpen(RawHttpServer.Serving(Payload)).DownloadToFileAsync("a.bin", path);
        new FileInfo(path).Length.Should().Be(PayloadSize);
    }

    [TestMethod]
    public async Task DownloadPublicAsync_ShouldDownloadTheObject_GivenNoOptions()
    {
        var bytes = await this.ServeAndOpen(RawHttpServer.Serving(Payload)).DownloadPublicAsync("a.bin");
        bytes.Should().HaveCount(PayloadSize);
    }

    [TestMethod]
    public async Task DownloadPublicToFileAsync_ShouldSaveTheObject_GivenNoOptions()
    {
        var path = Path.Combine(this.directory, "a.bin");
        await this.ServeAndOpen(RawHttpServer.Serving(Payload)).DownloadPublicToFileAsync("a.bin", path);
        new FileInfo(path).Length.Should().Be(PayloadSize);
    }

    [TestMethod]
    public async Task DownloadSpecificVersionAsync_ShouldDownloadTheVersionWithoutANonce_GivenNoOptions()
    {
        var bytes = await this.ServeAndOpen(RawHttpServer.Serving(Payload)).DownloadSpecificVersionAsync("a.bin", VersionId);
        using (new AssertionScope())
        {
            bytes.Should().HaveCount(PayloadSize);
            this.server.Requests.Should().ContainSingle().Which.Should().Contain($"versionId={VersionId}").And.NotContain("cacheNonce");
        }
    }

    [TestMethod]
    public async Task Download_ShouldReportThePercentageToTheLegacyCallback_GivenAContentLength()
    {
        var percentages = new ConcurrentBag<float>();
        await this.ServeAndOpen(RawHttpServer.Serving(Payload)).Download("a.bin", (_, percent) => percentages.Add(percent));
        await Task.Delay(TimeSpan.FromMilliseconds(200));
        percentages.Should().Contain(100f, "the shipped percentage callback keeps working");
    }

    private Supabase.Storage.Interfaces.IStorageFileApi<FileObject> ServeAndOpen(RawHttpServer served)
    {
        this.server = served;
        return new Client($"{this.server.Url}/storage/v1", new Dictionary<string, string> { { "Authorization", "Bearer test-key" } }).From("bucket");
    }

    private void ShouldHaveReportedTheWholeObject()
    {
        using (new AssertionScope())
        {
            this.reports.Select(report => report.BytesTransferred).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems("every report moves the count forward");
            this.reports.Should().OnlyContain(report => report.TotalBytes == PayloadSize, "the total is the Content-Length in every report");
            this.reports.Last().BytesTransferred.Should().Be(PayloadSize, "the last report counts every byte");
        }
    }

    private DownloadRequestOptions Options(TransformOptions? transform = null) => new() { Transform = transform, Progress = ProgressRecording.Into(this.reports) };

    private static byte[] Gzip(byte[] data)
    {
        using var compressed = new MemoryStream();
        using (var gzip = new GZipStream(compressed, CompressionMode.Compress, true))
            gzip.Write(data, 0, data.Length);

        return compressed.ToArray();
    }
}
