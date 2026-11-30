using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;
using Supabase.Storage.FileBuckets.Common;

namespace Storage.Tests.FileBuckets.UpdateBucketLifecycle;

/// <summary>End-to-end tests for <c>UpdateBucketLifecycleAsync</c> against the local stack with lifecycles enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class BucketLifecycleReplacementE2ETests : StorageE2EFixture
{
    [TestMethod]
    public async Task UpdateBucketLifecycleAsync_ShouldReplaceThePreviousRules()
    {
        var id = await this.NewBucket(new BucketUpsertOptions { VersioningStatus = BucketVersioningStatus.Enabled });
        await this.Storage.UpdateBucketLifecycleAsync(id, new BucketLifecycle { Rules = new[] { Rule("first", 7) } });
        var updated = await this.Storage.UpdateBucketLifecycleAsync(id, new BucketLifecycle { Rules = new[] { Rule("second", 30) } });
        updated.Rules.Select(rule => rule.Id).Should().Equal("second");
    }

    private static LifecycleRule Rule(string id, int days) => new()
    {
        Id = id,
        Status = LifecycleRuleStatus.Enabled,
        NoncurrentVersionExpiration = new NoncurrentVersionExpiration { NoncurrentDays = days }
    };
}
