using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Storage.Tests.Support;
using Supabase.Storage;
using Supabase.Storage.FileBuckets.Common;
using Supabase.Storage.FileBuckets.DownloadStream;

namespace Storage.Tests.FileBuckets.ProgressReporting;

/// <summary>
/// Contract tests for the progress a streamed download reports as the caller reads its body.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class FileDownloadProgressContractTests
{
    private const int PayloadSize = 5000;
    private const int ReadSize = 1000;
    private const int PartialSize = 5;
    private const string CallbackFailure = "the callback failed";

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
    public async Task Content_ShouldReportTheBytesReadAfterEachRead_GivenAsyncReads()
    {
        using var download = await this.OpenAsync(RawHttpServer.Serving(Payload));
        await ReadToEndAsync(download.Content);
        this.ShouldHaveReportedTheWholeBody();
    }

    [TestMethod]
    public async Task Content_ShouldReportTheBytesReadAfterEachRead_GivenSyncReads()
    {
        using var download = await this.OpenAsync(RawHttpServer.Serving(Payload));
        var buffer = new byte[ReadSize];
        while (download.Content.Read(buffer, 0, buffer.Length) > 0)
        {
        }

        this.ShouldHaveReportedTheWholeBody();
    }

    [TestMethod]
    public async Task ReadAsBytesAsync_ShouldReportTheBytesRead()
    {
        using var download = await this.OpenAsync(RawHttpServer.Serving(Payload));
        await download.ReadAsBytesAsync();
        this.ShouldHaveReportedTheWholeBody();
    }

    [TestMethod]
    public async Task SaveAsync_ShouldReportTheBytesWritten()
    {
        using var download = await this.OpenAsync(RawHttpServer.Serving(Payload));
        await download.SaveAsync(Path.Combine(this.directory, "a.bin"));
        this.ShouldHaveReportedTheWholeBody();
    }

    [TestMethod]
    public async Task Content_ShouldReportNothingMore_GivenReadsPastTheEnd()
    {
        using var download = await this.OpenAsync(RawHttpServer.Serving(Payload));
        await ReadToEndAsync(download.Content);
        var atEnd = this.reports.Count;
        await ReadSomeAsync(download.Content);
        this.reports.Should().HaveCount(atEnd, "no report says a transfer is complete");
    }

    [TestMethod]
    public async Task Content_ShouldReportOnceWithZeroBytes_GivenAnEmptyBody()
    {
        using var download = await this.OpenAsync(RawHttpServer.Serving(Array.Empty<byte>()));
        await ReadToEndAsync(download.Content);
        this.reports.Should().Equal(new[] { new TransferProgress { BytesTransferred = 0, TotalBytes = 0 } }, "a zero-byte body gets exactly one report");
    }

    [TestMethod]
    public async Task Content_ShouldReportAnUnknownTotal_GivenNoContentLength()
    {
        using var download = await this.OpenAsync(RawHttpServer.ServingWithoutLength(Payload));
        await ReadToEndAsync(download.Content);
        using (new AssertionScope())
        {
            this.reports.Should().OnlyContain(report => report.TotalBytes == null);
            this.reports.Last().BytesTransferred.Should().Be(PayloadSize);
        }
    }

    [TestMethod]
    public async Task Content_ShouldKeepReporting_GivenAnEmptyReadBeforeTheBody()
    {
        using var download = await this.OpenAsync(RawHttpServer.Serving(Payload));
        ReadNothing(download.Content);
        await ReadToEndAsync(download.Content);
        using (new AssertionScope())
        {
            this.reports.Should().OnlyContain(report => report.BytesTransferred > 0, "reading nothing moves nothing");
            this.ShouldHaveReportedTheWholeBody();
        }
    }

    [TestMethod]
    public async Task Content_ShouldReportNothing_GivenTheDownloadIsDisposedBeforeAnyRead()
    {
        var download = await this.OpenAsync(RawHttpServer.Serving(Payload));
        download.Dispose();
        await AfterAnyOutcome(ReadSomeAsync(download.Content));
        this.reports.Should().BeEmpty("the callback never runs after the body has ended");
    }

    [TestMethod]
    public async Task Content_ShouldReportNothing_GivenTheContentIsDisposedBeforeAnyRead()
    {
        using var download = await this.OpenAsync(RawHttpServer.Serving(Payload));
        download.Content.Dispose();
        await AfterAnyOutcome(Task.Run(() => ReadSome(download.Content)));
        this.reports.Should().BeEmpty("a read after the stream is disposed reports nothing");
    }

    [TestMethod]
    public async Task Content_ShouldReportOnce_GivenAnEmptyBodyIsReadPastTheEnd()
    {
        using var download = await this.OpenAsync(RawHttpServer.Serving(Array.Empty<byte>()));
        await ReadSomeAsync(download.Content);
        await ReadSomeAsync(download.Content);
        this.reports.Should().ContainSingle("the end of the body closes the report");
    }

    [TestMethod]
    public async Task Content_ShouldReportNothingMore_GivenAReadIsCancelled()
    {
        using var download = await this.OpenAsync(RawHttpServer.Serving(Payload));
        await ReadSomeAsync(download.Content);
        var beforeCancel = this.reports.Count;
        await FluentActions.Awaiting(() => download.Content.ReadAsync(new byte[ReadSize], 0, ReadSize, new CancellationToken(true))).Should().ThrowAsync<OperationCanceledException>();
        await ReadToEndAsync(download.Content);
        this.reports.Should().HaveCount(beforeCancel, "the callback never runs after the body has failed");
    }

    [TestMethod]
    public async Task Content_ShouldReportNothingMore_GivenASyncReadFails()
    {
        using var download = await this.OpenAsync(RawHttpServer.Serving(Payload));
        ReadSome(download.Content);
        var beforeFailure = this.reports.Count;
        download.Content.Invoking(content => content.Read(new byte[ReadSize], -1, ReadSize)).Should().Throw<ArgumentOutOfRangeException>();
        await ReadToEndAsync(download.Content);
        this.reports.Should().HaveCount(beforeFailure, "the callback never runs after the body has failed");
    }

    [TestMethod]
    public async Task Content_ShouldReportTheBytesBeforeTheDropAndNothingAfter_GivenTheConnectionDrops()
    {
        using var download = await this.OpenAsync(RawHttpServer.CutShort(PayloadSize, new byte[PartialSize]));
        var buffer = new byte[ReadSize];
        var firstRead = await download.Content.ReadAsync(buffer, 0, buffer.Length);
        await FluentActions.Awaiting(() => download.Content.ReadAsync(buffer, 0, buffer.Length)).Should().ThrowAsync<HttpRequestException>();
        this.reports.Should().Equal(new[] { new TransferProgress { BytesTransferred = firstRead, TotalBytes = PayloadSize } });
    }

    [TestMethod]
    public async Task Content_ShouldReportNothingMore_GivenASyncReadHitsADrop()
    {
        using var download = await this.OpenAsync(RawHttpServer.CutShort(PayloadSize, new byte[PartialSize]));
        var buffer = new byte[ReadSize];
        var firstRead = download.Content.Read(buffer, 0, buffer.Length);
        download.Content.Invoking(content => content.Read(buffer, 0, buffer.Length)).Should().Throw<HttpRequestException>();
        this.reports.Should().Equal(new[] { new TransferProgress { BytesTransferred = firstRead, TotalBytes = PayloadSize } });
    }

    [TestMethod]
    public async Task Content_ShouldFailTheRead_GivenTheCallbackThrows()
    {
        var progress = Substitute.For<IProgress<TransferProgress>>();
        progress.When(p => p.Report(Arg.Any<TransferProgress>())).Do(_ => throw new InvalidOperationException(CallbackFailure));
        using var download = await this.OpenAsync(RawHttpServer.Serving(Payload), new DownloadRequestOptions { Progress = progress });
        await FluentActions.Awaiting(() => download.Content.ReadAsync(new byte[ReadSize], 0, ReadSize)).Should().ThrowAsync<InvalidOperationException>().WithMessage(CallbackFailure);
    }

    [TestMethod]
    public async Task DownloadStreamAsync_ShouldDownloadTheTransformedImageWithTheNonce_GivenOptions()
    {
        var options = new DownloadRequestOptions { Transform = new TransformOptions { Width = 100 }, CacheNonce = "n1", Progress = ProgressRecording.Into(this.reports) };
        using var download = await this.OpenAsync(RawHttpServer.Serving(Payload), options);
        using (new AssertionScope())
        {
            this.server.Requests.Should().ContainSingle().Which.Should().StartWith("GET /storage/v1/render/image/authenticated/bucket/a.bin?").And.Contain("cacheNonce=n1");
            download.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        }
    }

    private async Task<FileDownload> OpenAsync(RawHttpServer served, DownloadRequestOptions? options = null)
    {
        this.server = served;
        var bucket = new Client($"{this.server.Url}/storage/v1", new Dictionary<string, string> { { "Authorization", "Bearer test-key" } }).From("bucket");
        return await bucket.DownloadStreamAsync("a.bin", options ?? new DownloadRequestOptions { Progress = ProgressRecording.Into(this.reports) });
    }

    private void ShouldHaveReportedTheWholeBody()
    {
        using (new AssertionScope())
        {
            this.reports.Select(report => report.BytesTransferred).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems("every report moves the count forward");
            this.reports.Should().OnlyContain(report => report.TotalBytes == PayloadSize);
            this.reports.Last().BytesTransferred.Should().Be(PayloadSize, "the last report counts every byte the caller read");
        }
    }

    private static Task<int> ReadSomeAsync(Stream content) => content.ReadAsync(new byte[ReadSize], 0, ReadSize);

    private static int ReadSome(Stream content) => content.Read(new byte[ReadSize], 0, ReadSize);

    private static int ReadNothing(Stream content) => content.Read(Array.Empty<byte>(), 0, 0);

    private static Task AfterAnyOutcome(Task read) => read.ContinueWith(_ => { }, TaskScheduler.Default);

    private static async Task ReadToEndAsync(Stream content)
    {
        var buffer = new byte[ReadSize];
        while (await content.ReadAsync(buffer, 0, buffer.Length) > 0)
        {
        }
    }
}
