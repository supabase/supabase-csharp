using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage;
using Supabase.Storage.FileBuckets.Common;
using Supabase.Storage.FileBuckets.ResumableUpload;
using Supabase.Storage.Interfaces;
using FileOptions = Supabase.Storage.FileOptions;

namespace Storage.Tests.FileBuckets.ResumableUpload;

public abstract class ResumableUploadContractFixture
{
    protected const string BucketId = "bucket";
    protected const string ObjectPath = "a.bin";
    protected const int ChunkSize = 4096;
    protected const int PayloadSize = 10_000;
    protected const string Token = "test-key";

    protected static readonly byte[] Payload = RandomPayload();

    protected readonly List<TransferProgress> Reports = new();

    protected TusServer Server { get; private set; } = null!;

    protected FakeTimeProvider Time { get; private set; } = null!;

    protected string Directory { get; private set; } = null!;

    protected string StoreDirectory => Path.Combine(this.Directory, "store");

    protected string SourceFile => Path.Combine(this.Directory, "source.bin");

    protected IStorageFileApi<FileObject> Bucket { get; private set; } = null!;

    protected ResumableUploadOptions Quick { get; } = new() { ChunkSize = ChunkSize, RetryDelays = new[] { TimeSpan.Zero, TimeSpan.Zero } };

    [TestInitialize]
    public void InitializeServer()
    {
        this.Server = new TusServer();
        this.Time = new FakeTimeProvider();
        this.Directory = System.IO.Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())).FullName;
        File.WriteAllBytes(this.SourceFile, Payload);
        this.Bucket = this.BucketWith(_ => { });
    }

    [TestCleanup]
    public void CleanUpServer()
    {
        this.Server.HoldsChunksUntil?.TrySetResult(true);
        this.Server.Dispose();
        System.IO.Directory.Delete(this.Directory, true);
    }

    protected IStorageFileApi<FileObject> BucketWith(Action<ClientOptions> configure, string bucketId = BucketId, string? directory = null)
    {
        var options = new ClientOptions
        {
            ResumableUploadStore = new FileResumableUploadStore(directory ?? this.StoreDirectory),
            TimeProvider = this.Time,
        };
        configure(options);
        return new Client(this.Server.StorageUrl, options, new Dictionary<string, string> { { "Authorization", $"Bearer {Token}" } }).From(bucketId);
    }

    protected FileOptions Options(Action<FileOptions>? configure = null)
    {
        var options = new FileOptions { Progress = ProgressRecording.Into(this.Reports) };
        configure?.Invoke(options);
        return options;
    }

    protected IResumableUpload Start(ResumableUploadOptions? resumable = null, FileOptions? options = null) =>
        this.Bucket.StartResumableUpload(Payload, ObjectPath, options ?? this.Options(), resumable ?? this.Quick);

    protected async Task<IReadOnlyList<ResumableUploadRecord>> RecordsAsync() => await this.Bucket.ListResumableUploadsAsync();

    protected async Task UntilAsync(Func<bool> condition)
    {
        var until = DateTime.UtcNow + TimeSpan.FromSeconds(20);
        while (!condition())
        {
            DateTime.UtcNow.Should().BeBefore(until, "the condition is reached");
            await Task.Delay(20);
        }
    }

    protected static async Task<Exception> FailureOf(Task task) =>
        (await FluentActions.Awaiting(() => task).Should().ThrowAsync<Exception>()).Which;

    private static byte[] RandomPayload()
    {
        var payload = new byte[PayloadSize];
        new Random(5).NextBytes(payload);
        return payload;
    }
}
