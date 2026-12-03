using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage.Exceptions;

namespace Storage.Tests.AnalyticsBuckets.CreateBucket;

/// <summary>End-to-end tests for <c>CreateBucketAsync</c> against the local stack with Iceberg enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class AnalyticsBucketCreationE2ETests : IcebergE2EFixture
{
    [TestMethod]
    public async Task CreateBucketAsync_ShouldCreateABucketThatIsListed()
    {
        var listed = await this.Storage.Analytics.ListBucketsAsync();
        using (new AssertionScope())
        {
            listed.Select(bucket => bucket.Name).Should().Contain(this.BucketName, "the fixture created it");
            listed.Single(bucket => bucket.Name == this.BucketName).CreatedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        }
    }

    [TestMethod]
    public async Task CreateBucketAsync_ShouldThrow_GivenTheNameIsTaken()
    {
        var act = () => this.Storage.Analytics.CreateBucketAsync(this.BucketName);
        await act.Should().ThrowAsync<SupabaseStorageException>();
    }
}
