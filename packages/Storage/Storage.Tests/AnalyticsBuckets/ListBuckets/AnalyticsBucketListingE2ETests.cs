using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage.AnalyticsBuckets.ListBuckets;

namespace Storage.Tests.AnalyticsBuckets.ListBuckets;

/// <summary>End-to-end tests for <c>ListBucketsAsync</c> against the local stack with Iceberg enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class AnalyticsBucketListingE2ETests : IcebergE2EFixture
{
    [TestMethod]
    public async Task ListBucketsAsync_ShouldFilterBySearch()
    {
        var found = await this.Storage.Analytics.ListBucketsAsync(new ListAnalyticsBucketsOptions { Search = this.BucketName });
        found.Select(bucket => bucket.Name).Should().Equal(this.BucketName);
    }

    [TestMethod]
    public async Task ListBucketsAsync_ShouldHonorLimit()
    {
        var found = await this.Storage.Analytics.ListBucketsAsync(new ListAnalyticsBucketsOptions { Limit = 1 });
        found.Should().HaveCount(1);
    }
}
