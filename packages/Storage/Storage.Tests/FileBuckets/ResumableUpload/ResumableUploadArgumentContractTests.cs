using System;
using System.IO;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Supabase.Storage.FileBuckets.ResumableUpload;

namespace Storage.Tests.FileBuckets.ResumableUpload;

/// <summary>
/// Contract tests for the checks a resumable upload makes before it sends anything.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ResumableUploadArgumentContractTests : ResumableUploadContractFixture
{
    [TestMethod]
    [DataRow("")]
    [DataRow("../escape.bin")]
    public void StartResumableUpload_ShouldThrowBeforeAnyRequest_GivenAnInvalidPath(string path)
    {
        this.Bucket.Invoking(bucket => bucket.StartResumableUpload(Payload, path)).Should().Throw<ArgumentException>().WithParameterName("supabasePath");
        this.Server.Requests.Should().BeEmpty();
    }

    [TestMethod]
    public void StartResumableUpload_ShouldSayThePathIsRequired_GivenNoPath() =>
        this.Bucket.Invoking(bucket => bucket.StartResumableUpload(Payload, " ")).Should().Throw<ArgumentException>().WithMessage("The object path is required.*");

    [TestMethod]
    public void StartResumableUpload_ShouldNameTheOption_GivenAnOptionThatIsNotValid()
    {
        using (new AssertionScope())
        {
            this.Bucket.Invoking(bucket => bucket.StartResumableUpload(Payload, ObjectPath, null, new ResumableUploadOptions { ChunkSize = 0 })).Should().Throw<ArgumentException>().WithMessage("The chunk size must be positive.*");
            this.Bucket.Invoking(bucket => bucket.StartResumableUpload(Payload, ObjectPath, null, new ResumableUploadOptions { RetryDelays = null! })).Should().Throw<ArgumentException>().WithMessage("The retry delays must be*");
            this.Bucket.Invoking(bucket => bucket.StartResumableUpload(Payload, ObjectPath, null, new ResumableUploadOptions { RetryBudget = TimeSpan.FromSeconds(-1) })).Should().Throw<ArgumentException>().WithMessage("The retry budget must not be negative.*");
            this.Bucket.Invoking(bucket => bucket.StartResumableUpload(Substitute.For<Stream>(), ObjectPath)).Should().Throw<ArgumentException>().WithMessage("The source must be a stream that can be read and repositioned.*");
        }
    }

    [TestMethod]
    public void StartResumableUpload_ShouldThrowAndLeaveTheFileClosed_GivenAnInvalidPath()
    {
        this.Bucket.Invoking(bucket => bucket.StartResumableUpload(this.SourceFile, "")).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => File.Open(this.SourceFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose()).Should().NotThrow();
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    public void StartResumableUpload_ShouldThrow_GivenAChunkSizeThatIsNotPositive(int chunkSize) =>
        this.Bucket.Invoking(bucket => bucket.StartResumableUpload(Payload, ObjectPath, null, new ResumableUploadOptions { ChunkSize = chunkSize }))
            .Should().Throw<ArgumentException>().WithParameterName("resumableOptions");

    [TestMethod]
    public void StartResumableUpload_ShouldThrow_GivenANegativeRetryDelay() =>
        this.Bucket.Invoking(bucket => bucket.StartResumableUpload(Payload, ObjectPath, null, new ResumableUploadOptions { RetryDelays = new[] { TimeSpan.FromSeconds(-1) } }))
            .Should().Throw<ArgumentException>().WithParameterName("resumableOptions");

    [TestMethod]
    public void StartResumableUpload_ShouldThrow_GivenNoRetryDelays() =>
        this.Bucket.Invoking(bucket => bucket.StartResumableUpload(Payload, ObjectPath, null, new ResumableUploadOptions { RetryDelays = null! }))
            .Should().Throw<ArgumentException>().WithParameterName("resumableOptions");

    [TestMethod]
    public void StartResumableUpload_ShouldThrow_GivenANegativeBudget() =>
        this.Bucket.Invoking(bucket => bucket.StartResumableUpload(Payload, ObjectPath, null, new ResumableUploadOptions { RetryBudget = TimeSpan.FromSeconds(-1) }))
            .Should().Throw<ArgumentException>().WithParameterName("resumableOptions");

    [TestMethod]
    public void StartResumableUpload_ShouldAcceptAZeroBudgetAndZeroChunkDelays()
    {
        var upload = this.Bucket.StartResumableUpload(Payload, ObjectPath, null, new ResumableUploadOptions { RetryBudget = TimeSpan.Zero, RetryDelays = new[] { TimeSpan.Zero } });
        upload.Completion.Wait(TimeSpan.FromSeconds(20)).Should().BeTrue();
    }

    [TestMethod]
    public void StartResumableUpload_ShouldThrow_GivenAStreamThatCannotSeek()
    {
        var stream = Substitute.For<Stream>();
        stream.CanRead.Returns(true);
        stream.CanSeek.Returns(false);
        this.Bucket.Invoking(bucket => bucket.StartResumableUpload(stream, ObjectPath)).Should().Throw<ArgumentException>().WithParameterName("source");
    }

    [TestMethod]
    public void StartResumableUpload_ShouldThrow_GivenAStreamThatCannotBeRead()
    {
        var stream = Substitute.For<Stream>();
        stream.CanRead.Returns(false);
        stream.CanSeek.Returns(true);
        this.Bucket.Invoking(bucket => bucket.StartResumableUpload(stream, ObjectPath)).Should().Throw<ArgumentException>().WithParameterName("source");
    }

    [TestMethod]
    public void StartResumableUpload_ShouldThrowFileNotFound_GivenAMissingFile() =>
        this.Bucket.Invoking(bucket => bucket.StartResumableUpload(Path.Combine(this.Directory, "missing.bin"), ObjectPath)).Should().Throw<FileNotFoundException>();

    [TestMethod]
    public async Task StartResumableUpload_ShouldUseTheDefaultStore_GivenNoStoreInTheOptions()
    {
        var upload = this.BucketWith(options => options.ResumableUploadStore = null).StartResumableUpload(Array.Empty<byte>(), ObjectPath);
        (await upload.Completion).ObjectId.Should().Be(Storage.Tests.Support.TusServer.ObjectId);
    }

    [TestMethod]
    public void ResumableUploadSource_ShouldConvertAPathBytesAndAStream()
    {
        using var stream = new MemoryStream();
        ResumableUploadSource[] sources = { "a.bin", Payload, stream };
        sources.Should().HaveCount(3);
    }
}
