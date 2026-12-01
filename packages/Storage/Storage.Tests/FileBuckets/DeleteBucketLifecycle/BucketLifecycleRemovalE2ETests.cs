using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;
using Supabase.Storage.Exceptions;
using Supabase.Storage.FileBuckets.Common;

namespace Storage.Tests.FileBuckets.DeleteBucketLifecycle;

/// <summary>End-to-end tests for <c>DeleteBucketLifecycleAsync</c> against the local stack with lifecycles enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class BucketLifecycleRemovalE2ETests : StorageE2EFixture
{
    [TestMethod]
    public async Task DeleteBucketLifecycleAsync_ShouldLeaveNoPolicyToRead()
    {
        var id = await this.NewBucket(new BucketUpsertOptions { VersioningStatus = BucketVersioningStatus.Enabled });
        var rule = new LifecycleRule { Id = "expire-old", Status = LifecycleRuleStatus.Enabled, NoncurrentVersionExpiration = new NoncurrentVersionExpiration { NoncurrentDays = 7 } };
        await this.Storage.UpdateBucketLifecycleAsync(id, new BucketLifecycle { Rules = new[] { rule } });
        await this.Storage.DeleteBucketLifecycleAsync(id);
        var read = () => this.Storage.GetBucketLifecycleAsync(id);
        await read.Should().ThrowAsync<SupabaseStorageException>("a bucket without a policy has none to return");
    }
}
