using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;

namespace Storage.Tests.AnalyticsBuckets.DeleteBucket;

/// <summary>End-to-end tests for <c>DeleteBucketAsync</c> against the local stack with Iceberg enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class AnalyticsBucketRemovalE2ETests : IcebergE2EFixture
{
    [TestMethod]
    public async Task DeleteBucketAsync_ShouldRemoveTheBucketFromTheListing()
    {
        await this.Storage.Analytics.DeleteBucketAsync(this.BucketName);
        (await this.Storage.Analytics.ListBucketsAsync()).Select(bucket => bucket.Name).Should().NotContain(this.BucketName);
    }
}
