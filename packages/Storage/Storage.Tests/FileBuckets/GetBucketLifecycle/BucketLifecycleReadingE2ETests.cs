using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;
using Supabase.Storage.FileBuckets.Common;

namespace Storage.Tests.FileBuckets.GetBucketLifecycle;

/// <summary>End-to-end tests for <c>GetBucketLifecycleAsync</c> against the local stack with lifecycles enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class BucketLifecycleReadingE2ETests : StorageE2EFixture
{
    [TestMethod]
    public async Task GetBucketLifecycleAsync_ShouldReturnTheRulesLastPut()
    {
        var id = await this.NewBucket(new BucketUpsertOptions { VersioningStatus = BucketVersioningStatus.Enabled });
        var rule = new LifecycleRule { Id = "expire-old", Status = LifecycleRuleStatus.Enabled, NoncurrentVersionExpiration = new NoncurrentVersionExpiration { NoncurrentDays = 7 } };
        await this.Storage.UpdateBucketLifecycleAsync(id, new BucketLifecycle { Rules = new[] { rule } });
        var read = await this.Storage.GetBucketLifecycleAsync(id);
        using (new AssertionScope())
        {
            read.Rules.Should().ContainSingle().Which.Id.Should().Be("expire-old");
            read.Rules.Single().NoncurrentVersionExpiration!.NoncurrentDays.Should().Be(7);
        }
    }
}
