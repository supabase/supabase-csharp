using System;
using System.Collections.Generic;
using System.IO;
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
using Supabase.Storage.FileBuckets.ResumableUpload;
using Supabase.Storage.Interfaces;
using FileOptions = Supabase.Storage.FileOptions;

namespace Storage.Tests.FileBuckets.ResumableUpload;

/// <summary>
/// End-to-end tests for the resumable upload against the local stack, on a uniquely named private bucket that
/// <see cref="StorageE2EFixture"/> tears down.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class ResumableUploadTests : StorageE2EFixture
{
    private const int ChunkSize = 6 * 1024 * 1024;
    private const int FileSize = 13 * 1024 * 1024;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private readonly List<TransferProgress> reports = new();
    private string directory = null!;
    private string source = null!;

    [TestInitialize]
    public async Task TestInitialize()
    {
        this.directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())).FullName;
        this.source = Path.Combine(this.directory, "source.bin");
        var content = new byte[FileSize];
        new Random(11).NextBytes(content);
        await File.WriteAllBytesAsync(this.source, content);
    }

    [TestCleanup]
    public void TestCleanup() => Directory.Delete(this.directory, true);

    [TestMethod]
    public async Task StartResumableUpload_ShouldStoreTheWholeFile_GivenAMultiChunkFile()
    {
        var bucket = this.ClientWithStore("a").From(await this.NewBucket());
        var result = await bucket.StartResumableUpload(this.source, "big.bin", new FileOptions { Progress = ProgressRecording.Into(this.reports) }).Completion;
        using (new AssertionScope())
        {
            result.ObjectId.Should().NotBeNullOrEmpty();
            (await bucket.DownloadAsync("big.bin", new DownloadRequestOptions())).Should().Equal(await File.ReadAllBytesAsync(this.source));
            this.reports.Last().Should().Be(new TransferProgress { BytesTransferred = FileSize, TotalBytes = FileSize });
            this.reports.Select(report => report.BytesTransferred).Should().Contain(ChunkSize, "the first chunk is confirmed by the server at the chunk size");
        }
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldStoreTheFile_GivenASignedUploadAndNoSession()
    {
        var bucketId = await this.NewBucket();
        var signed = await this.Storage.From(bucketId).CreateUploadSignedUrlAsync("signed.bin");
        var anonymous = new Client(Helpers.StorageUrl, new Dictionary<string, string>()).From(bucketId);
        var result = await anonymous.StartResumableUpload(this.source, "signed.bin", resumableOptions: new ResumableUploadOptions { SignedUrl = signed }).Completion;
        (await this.Storage.From(bucketId).DownloadAsync("signed.bin", new DownloadRequestOptions())).Should().HaveCount(FileSize, result.Path);
    }

    [TestMethod]
    public async Task ResumeResumableUploadAsync_ShouldFinishFromTheServerOffset_GivenASecondClientOnTheSameStore()
    {
        var bucketId = await this.NewBucket();
        await this.StartPausedAfterTheFirstChunkAsync(this.ClientWithStore("shared").From(bucketId), "restart.bin");
        var afterRestart = this.ClientWithStore("shared").From(bucketId);
        var record = (await afterRestart.ListResumableUploadsAsync()).Should().ContainSingle().Subject;
        this.reports.Clear();
        var resumed = await afterRestart.ResumeResumableUploadAsync(record.UploadId, this.source, new FileOptions { Progress = ProgressRecording.Into(this.reports) });
        await resumed.Completion;
        using (new AssertionScope())
        {
            record.ObjectPath.Should().Be("restart.bin");
            this.reports.First().BytesTransferred.Should().BeGreaterOrEqualTo(ChunkSize, "bytes the server already holds are never sent twice");
            (await this.Storage.From(bucketId).DownloadAsync("restart.bin", new DownloadRequestOptions())).Should().Equal(await File.ReadAllBytesAsync(this.source));
            (await afterRestart.ListResumableUploadsAsync()).Should().BeEmpty("a finished upload leaves no record");
        }
    }

    [TestMethod]
    public async Task CancelAsync_ShouldRemoveTheRecordAndStoreNothing_GivenAPausedUpload()
    {
        var bucket = this.ClientWithStore("cancel").From(await this.NewBucket());
        var upload = await this.StartPausedAfterTheFirstChunkAsync(bucket, "cancelled.bin");
        var uploadUrl = (await bucket.ListResumableUploadsAsync()).Single().UploadUrl;
        await upload.CancelAsync();
        using (new AssertionScope())
        {
            (await TusStatusOfAsync(uploadUrl)).Should().BeOneOf(new[] { 404, 410 }, "cancel terminates the upload on the server");
            await FluentActions.Awaiting(() => upload.Completion).Should().ThrowAsync<OperationCanceledException>();
            (await bucket.ListResumableUploadsAsync()).Should().BeEmpty();
            (await bucket.ExistsAsync("cancelled.bin")).Should().BeFalse();
        }
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldStoreAnEmptyObject_GivenAnEmptyFile()
    {
        var bucket = this.ClientWithStore("empty").From(await this.NewBucket());
        var result = await bucket.StartResumableUpload(Array.Empty<byte>(), "empty.bin", new FileOptions { Progress = ProgressRecording.Into(this.reports) }).Completion;
        using (new AssertionScope())
        {
            result.ObjectId.Should().NotBeNullOrEmpty();
            this.reports.Should().Equal(new TransferProgress { BytesTransferred = 0, TotalBytes = 0 });
            (await bucket.ListResumableUploadsAsync()).Should().BeEmpty("an upload finished by its creation never writes a record");
        }
    }

    [TestMethod]
    public async Task StartResumableUpload_ShouldFailWithAlreadyExists_GivenAnExistingObjectAndNoUpsert()
    {
        var bucket = this.ClientWithStore("exists").From(await this.NewBucket());
        await bucket.Upload(new byte[] { 1 }, "taken.bin");
        var thrown = await FluentActions.Awaiting(() => bucket.StartResumableUpload(this.source, "taken.bin").Completion).Should().ThrowAsync<SupabaseStorageException>();
        thrown.Which.Reason.Should().Be(FailureHint.Reason.AlreadyExists);
    }

    private static async Task<int> TusStatusOfAsync(Uri uploadUrl)
    {
        using var http = new System.Net.Http.HttpClient();
        using var request = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Head, uploadUrl);
        request.Headers.Add("Tus-Resumable", "1.0.0");
        request.Headers.Add("Authorization", $"Bearer {Helpers.ServiceKey}");
        request.Headers.Add("apikey", Helpers.ServiceKey);
        using var response = await http.SendAsync(request);
        return (int) response.StatusCode;
    }

    private Client ClientWithStore(string name) =>
        new(Helpers.StorageUrl, new ClientOptions { ResumableUploadStore = new FileResumableUploadStore(Path.Combine(this.directory, name)) },
            new Dictionary<string, string> { { "Authorization", $"Bearer {Helpers.ServiceKey}" } });

    private async Task<IResumableUpload> StartPausedAfterTheFirstChunkAsync(IStorageFileApi<FileObject> bucket, string path)
    {
        var started = new TaskCompletionSource<IResumableUpload>();
        var paused = new TaskCompletionSource();
        var progress = Substitute.For<IProgress<TransferProgress>>();
        progress.When(p => p.Report(Arg.Any<TransferProgress>())).Do(call =>
        {
            var report = call.ArgAt<TransferProgress>(0);
            this.reports.Add(report);
            if (report.BytesTransferred < ChunkSize)
                return;

            _ = started.Task.GetAwaiter().GetResult().PauseAsync();
            paused.TrySetResult();
        });
        var upload = bucket.StartResumableUpload(this.source, path, new FileOptions { Progress = progress });
        started.SetResult(upload);
        await paused.Task.WaitAsync(Patience);
        return upload;
    }
}
