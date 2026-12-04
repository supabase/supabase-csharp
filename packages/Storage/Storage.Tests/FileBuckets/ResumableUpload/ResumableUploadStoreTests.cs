using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage.FileBuckets.ResumableUpload;
using Supabase.TestSupport;

namespace Storage.Tests.FileBuckets.ResumableUpload;

/// <summary>
/// Tests for where the records of unfinished uploads are kept: in files that outlive the process, or in memory when no
/// directory can be written.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class ResumableUploadStoreTests
{
    private string directory = null!;

    [TestInitialize]
    public void TestInitialize() => this.directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

    [TestCleanup]
    public void TestCleanup()
    {
        if (Directory.Exists(this.directory))
            Directory.Delete(this.directory, true);
    }

    [TestMethod]
    public async Task ListAsync_ShouldReturnTheSavedRecord_GivenAFileStore()
    {
        var store = new FileResumableUploadStore(this.directory);
        await store.SaveAsync(Record("one"));
        (await new FileResumableUploadStore(this.directory).ListAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(Record("one"), "a second store on the directory sees what the first saved, as after a restart");
    }

    [TestMethod]
    public async Task ListAsync_ShouldReturnNothing_GivenADirectoryThatDoesNotExist() =>
        (await new FileResumableUploadStore(this.directory).ListAsync()).Should().BeEmpty();

    [TestMethod]
    public async Task SaveAsync_ShouldReplaceTheRecord_GivenTheSameUploadId()
    {
        var store = new FileResumableUploadStore(this.directory);
        await store.SaveAsync(Record("one"));
        await store.SaveAsync(Record("one", 7));
        (await store.ListAsync()).Should().ContainSingle().Which.Size.Should().Be(7);
    }

    [TestMethod]
    public async Task RemoveAsync_ShouldRemoveOnlyThatRecord_GivenSeveral()
    {
        var store = new FileResumableUploadStore(this.directory);
        await store.SaveAsync(Record("one"));
        await store.SaveAsync(Record("two"));
        await store.RemoveAsync("one");
        (await store.ListAsync()).Select(record => record.UploadId).Should().Equal("two");
    }

    [TestMethod]
    public async Task RemoveAsync_ShouldDoNothing_GivenAnUnknownId()
    {
        var store = new FileResumableUploadStore(this.directory);
        await store.SaveAsync(Record("one"));
        await store.RemoveAsync("unknown");
        (await store.ListAsync()).Should().ContainSingle();
    }

    [TestMethod]
    public async Task SaveAsync_ShouldKeepTheFileInTheDirectory_GivenAnIdThatLooksLikeAPath()
    {
        var store = new FileResumableUploadStore(this.directory);
        await store.SaveAsync(Record("../escape"));
        using (new AssertionScope())
        {
            Directory.GetFiles(this.directory).Should().ContainSingle();
            (await store.ListAsync()).Should().ContainSingle();
        }
    }

    [TestMethod]
    public void ResumableUploadOptions_ShouldDefaultToTheSixMebibyteChunkTheServerExpects() =>
        new ResumableUploadOptions().Should().Match<ResumableUploadOptions>(options =>
            options.ChunkSize == 6 * 1024 * 1024 && options.RetryBudget == TimeSpan.FromSeconds(120)
            && options.RetryDelays.SequenceEqual(new[] { TimeSpan.Zero, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(20) }));

    [TestMethod]
    public void Constructor_ShouldThrow_GivenNoDirectory() =>
        FluentActions.Invoking(() => new FileResumableUploadStore(" ")).Should().Throw<ArgumentException>().WithParameterName("directory").WithMessage("The directory is required.*");

    [TestMethod]
    public async Task DefaultStore_ShouldKeepRecordsInFiles_GivenAWritableUserDirectory()
    {
        Directory.CreateDirectory(this.directory);
        await new DefaultResumableUploadStore(this.directory).SaveAsync(Record("one"));
        (await new DefaultResumableUploadStore(this.directory).ListAsync()).Should().ContainSingle("the second store reads what the first wrote to disk");
    }

    [TestMethod]
    public async Task DefaultStore_ShouldWriteUnderTheSupabaseDirectoryOfTheUser()
    {
        await new DefaultResumableUploadStore(this.directory).SaveAsync(Record("one"));
        Directory.GetFiles(Path.Combine(this.directory, "Supabase", "Storage", "ResumableUploads")).Should().ContainSingle();
    }

    [TestMethod]
    public async Task DefaultStore_ShouldKeepRecordsInMemory_GivenAUserDirectoryThatCannotBeWritten()
    {
        Directory.CreateDirectory(this.directory);
        var blocker = Path.Combine(this.directory, "blocked");
        await File.WriteAllTextAsync(blocker, "a file where a directory is needed");
        var store = new DefaultResumableUploadStore(blocker);
        await store.SaveAsync(Record("one"));
        using (new AssertionScope())
        {
            (await store.ListAsync()).Should().ContainSingle();
            (await new DefaultResumableUploadStore(blocker).ListAsync()).Should().BeEmpty("memory does not outlive the store");
            await store.RemoveAsync("one");
            (await store.ListAsync()).Should().BeEmpty();
        }
    }

    [TestMethod]
    public async Task DefaultStore_ShouldKeepWhatItSavedBeforeMemory_GivenADirectoryThatStopsWorking()
    {
        var store = new DefaultResumableUploadStore(this.directory);
        await store.SaveAsync(Record("one"));
        Directory.Delete(this.directory, true);
        await File.WriteAllTextAsync(this.directory, "a file where the directory was");
        await store.SaveAsync(Record("two"));
        (await store.ListAsync()).Select(record => record.UploadId).Should().Equal("two");
    }

    [TestMethod]
    public async Task ListAsync_ShouldFail_GivenARecordThatCannotBeRead()
    {
        var store = new DefaultResumableUploadStore(this.directory);
        await store.SaveAsync(Record("one"));
        await File.WriteAllTextAsync(Directory.GetFiles(Path.Combine(this.directory, "Supabase", "Storage", "ResumableUploads")).Single(), "not json");
        await FluentActions.Awaiting(() => store.ListAsync()).Should().ThrowAsync<System.Text.Json.JsonException>("only a store that cannot be written falls back to memory");
    }

    [TestMethod]
    public async Task ListAsync_ShouldIgnoreFilesThatAreNotRecords_GivenAFileStore()
    {
        var store = new FileResumableUploadStore(this.directory);
        await store.SaveAsync(Record("one"));
        await File.WriteAllTextAsync(Path.Combine(this.directory, "notes.txt"), "not a record");
        (await store.ListAsync()).Should().ContainSingle();
    }

    [TestMethod]
    public async Task Stores_ShouldNotResumeOnTheCallersContext()
    {
        var file = new FileResumableUploadStore(this.directory);
        var fallback = new DefaultResumableUploadStore(this.directory + "-default");
        using (new AssertionScope())
        {
            BlockingCaller.Completes(() => file.SaveAsync(Record("one"))).Should().BeTrue();
            BlockingCaller.Completes(() => file.ListAsync()).Should().BeTrue();
            BlockingCaller.Completes(() => fallback.SaveAsync(Record("one"))).Should().BeTrue();
            BlockingCaller.Completes(() => fallback.ListAsync()).Should().BeTrue();
            BlockingCaller.Completes(() => fallback.RemoveAsync("one")).Should().BeTrue();
        }

        Directory.Delete(this.directory + "-default", true);
    }

    [TestMethod]
    public async Task DefaultStore_ShouldKeepRecordsInMemory_GivenNoUserDirectory()
    {
        var store = new DefaultResumableUploadStore("");
        await store.SaveAsync(Record("one"));
        using (new AssertionScope())
        {
            (await store.ListAsync()).Should().ContainSingle();
            (await new DefaultResumableUploadStore("").ListAsync()).Should().BeEmpty("memory does not outlive the store");
            Directory.Exists(Path.Combine("Supabase", "Storage", "ResumableUploads")).Should().BeFalse("an upload with nowhere to keep its record never writes into the working directory");
        }
    }

    private static ResumableUploadRecord Record(string id, long size = 3) => new()
    {
        UploadId = id,
        UploadUrl = new Uri("http://localhost/upload/" + id),
        BucketId = "bucket",
        ObjectPath = "a.bin",
        Size = size,
        Upsert = true,
        Metadata = new Dictionary<string, string> { ["objectName"] = "a.bin" },
        CreatedAt = new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero),
    };
}
