using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;
using Supabase.Storage.Exceptions;
using Supabase.Storage.FileBuckets.Common;

namespace Storage.Tests.FileBuckets.GetVersionInfo;

/// <summary>
/// End-to-end tests for <c>GetVersionInfoAsync</c> against the local stack, on a uniquely named versioned bucket
/// that <see cref="StorageE2EFixture"/> tears down.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class FileVersionInfoTests : StorageE2EFixture
{
    [TestMethod]
    public async Task GetVersionInfoAsync_ShouldDescribeTheCurrentVersion()
    {
        var bucket = this.Storage.From(await this.NewBucket(new BucketUpsertOptions { VersioningStatus = BucketVersioningStatus.Enabled }));
        var name = $"{Guid.NewGuid()}.txt";
        await bucket.Upload(Encoding.UTF8.GetBytes("first version"), name);
        var version = (await bucket.InfoAsync(name))!.Version;
        var info = await bucket.GetVersionInfoAsync(name, version);
        using (new AssertionScope())
        {
            info!.Version.Should().Be(version);
            info.ArchivedAt.Should().BeNull();
            info.IsDeleteMarker.Should().BeFalse();
            info.IsVersioned.Should().BeTrue();
        }
    }

    [TestMethod]
    public async Task GetVersionInfoAsync_ShouldDescribeAnOverwrittenVersionAsArchived()
    {
        var bucket = this.Storage.From(await this.NewBucket(new BucketUpsertOptions { VersioningStatus = BucketVersioningStatus.Enabled }));
        var name = $"{Guid.NewGuid()}.txt";
        await bucket.Upload(Encoding.UTF8.GetBytes("first version"), name);
        var version = (await bucket.InfoAsync(name))!.Version;
        await bucket.Upload(Encoding.UTF8.GetBytes("second version"), name, new FileOptions { Upsert = true });
        (await bucket.GetVersionInfoAsync(name, version))!.ArchivedAt.Should().NotBeNull();
    }

    [TestMethod]
    public async Task GetVersionInfoAsync_ShouldThrowNotFound_GivenADeleteMarker()
    {
        var bucket = this.Storage.From(await this.NewBucket(new BucketUpsertOptions { VersioningStatus = BucketVersioningStatus.Enabled }));
        var name = $"{Guid.NewGuid()}.txt";
        await bucket.Upload(Encoding.UTF8.GetBytes("first version"), name);
        await bucket.RemoveAsync(name);
        var marker = (await bucket.ListV2Async(new SearchV2Options { DeleteMarkers = ListingFilter.Only }))!.Objects.Single().Version;
        (await FluentActions.Awaiting(() => bucket.GetVersionInfoAsync(name, marker!))
            .Should().ThrowAsync<SupabaseStorageException>("a delete marker holds no object to describe"))
            .Which.Reason.Should().Be(FailureHint.Reason.NotFound);
    }
}
