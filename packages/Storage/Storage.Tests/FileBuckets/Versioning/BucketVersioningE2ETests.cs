using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;
using Supabase.Storage.FileBuckets.Common;

namespace Storage.Tests.FileBuckets.Versioning;

/// <summary>End-to-end tests for the versioning status of a bucket against the local stack with versioning enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class BucketVersioningE2ETests : StorageE2EFixture
{
    [TestMethod]
    public async Task CreateBucket_ShouldStoreTheVersioningStatusItWasGiven()
    {
        var id = await this.NewBucket(new BucketUpsertOptions { VersioningStatus = BucketVersioningStatus.Enabled });
        (await this.Storage.GetBucketAsync(id))!.VersioningStatus.Should().Be(BucketVersioningStatus.Enabled);
    }

    [TestMethod]
    public async Task UpdateBucket_ShouldSuspendVersioning()
    {
        var id = await this.NewBucket(new BucketUpsertOptions { VersioningStatus = BucketVersioningStatus.Enabled });
        await this.Storage.UpdateBucketAsync(id, new BucketUpsertOptions { VersioningStatus = BucketVersioningStatus.Suspended });
        (await this.Storage.GetBucketAsync(id))!.VersioningStatus.Should().Be(BucketVersioningStatus.Suspended);
    }
}
