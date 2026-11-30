using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;

namespace Storage.Tests.FileBuckets.Purge;

/// <summary>
/// End-to-end tests for the CDN purges. The local stack has no CDN: Storage sends each purge to the stub that
/// <c>scripts/dev/enable-storage-test-features.sh</c> starts, so these show what the SDK asked Storage to purge, not that a CDN dropped it.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class CdnPurgeE2ETests : StorageE2EFixture
{
    [TestInitialize]
    public Task ForgetEarlierPurges() => CdnPurgeStub.ClearAsync();

    [TestMethod]
    public async Task PurgeCache_ShouldAskTheCdnToPurgeTheObject()
    {
        var id = await this.NewBucket();
        var name = $"{Guid.NewGuid()}.txt";
        await this.Storage.From(id).Upload(new byte[] { 1 }, name);
        await this.Storage.From(id).PurgeCache(name);
        (await CdnPurgeStub.PurgesAsync()).Should().ContainSingle().Which.ToString().Should().Contain(name);
    }

    [TestMethod]
    public async Task PurgeBucketCache_ShouldAskTheCdnToPurgeTheBucket()
    {
        var id = await this.NewBucket();
        await this.Storage.PurgeBucketCache(id);
        var purge = (await CdnPurgeStub.PurgesAsync()).Should().ContainSingle().Which;
        (purge.GetProperty("type").GetString(), purge.GetProperty("bucketId").GetString()).Should().Be(("bucket", id));
    }

    [TestMethod]
    public async Task PurgeProjectCacheAsync_ShouldAskTheCdnToPurgeTheProject()
    {
        await this.Storage.PurgeProjectCacheAsync();
        (await CdnPurgeStub.PurgesAsync()).Should().ContainSingle().Which.GetProperty("type").GetString().Should().Be("tenant");
    }
}
