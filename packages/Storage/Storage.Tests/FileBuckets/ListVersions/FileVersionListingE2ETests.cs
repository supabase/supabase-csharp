using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;
using Supabase.Storage.FileBuckets.Common;

namespace Storage.Tests.FileBuckets.ListVersions;

/// <summary>End-to-end tests for listing the versions and delete markers of files against the local stack with versioning enabled.</summary>
[TestClass]
[TestCategory("E2E")]
public class FileVersionListingE2ETests : StorageE2EFixture
{
    [TestMethod]
    public async Task ListV2Async_ShouldListTheOverwrittenVersionOnlyWhenAskedForNoncurrentVersions()
    {
        var bucket = this.Storage.From(await this.NewBucket(new BucketUpsertOptions { VersioningStatus = BucketVersioningStatus.Enabled }));
        var name = $"{Guid.NewGuid()}.txt";
        await bucket.Upload(Encoding.UTF8.GetBytes("first"), name);
        await bucket.Upload(Encoding.UTF8.GetBytes("second"), name, new FileOptions { Upsert = true });
        var current = await bucket.ListV2Async();
        var noncurrent = await bucket.ListV2Async(new SearchV2Options { NoncurrentVersions = ListingFilter.Only });
        using (new AssertionScope())
        {
            current!.Objects.Select(file => file.Name).Should().Equal(name);
            noncurrent!.Objects.Select(file => file.Name).Should().Equal(name);
            noncurrent.Objects.Single().IsVersioned.Should().BeTrue();
        }
    }

    [TestMethod]
    public async Task ListV2Async_ShouldListADeleteMarkerOnceTheFileIsRemoved()
    {
        var bucket = this.Storage.From(await this.NewBucket(new BucketUpsertOptions { VersioningStatus = BucketVersioningStatus.Enabled }));
        var name = $"{Guid.NewGuid()}.txt";
        await bucket.Upload(Encoding.UTF8.GetBytes("content"), name);
        await bucket.RemoveAsync(name);
        var markers = await bucket.ListV2Async(new SearchV2Options { DeleteMarkers = ListingFilter.Only });
        markers!.Objects.Should().ContainSingle().Which.IsDeleteMarker.Should().BeTrue();
    }
}
