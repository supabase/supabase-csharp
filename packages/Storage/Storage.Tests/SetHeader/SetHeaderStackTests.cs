using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Storage.Tests.SetHeader;

/// <summary>
/// Drives the local Supabase stack with headers set after construction: a service-role <c>Authorization</c> set on an
/// anon client creates a bucket the anon key cannot, and <c>x-upsert</c> set on a file API replaces an existing file.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class SetHeaderStackTests : StorageE2EFixture
{
    private static readonly byte[] FirstContent = [0x1];
    private static readonly byte[] SecondContent = [0x2, 0x2];

    [TestMethod]
    public async Task CreateBucket_ShouldCreateTheBucket_GivenServiceRoleAuthorizationSetOnAnAnonClient()
    {
        var id = this.Track(Guid.NewGuid().ToString());
        await Helpers.GetPublicClient().SetHeader("Authorization", $"Bearer {Helpers.ServiceKey}").CreateBucketAsync(id);
        (await this.Storage.GetBucketAsync(id)).Should().NotBeNull("the anon key cannot create a bucket, so the set Authorization replaced the constructor's");
    }

    [TestMethod]
    public async Task Upload_ShouldReplaceTheFile_GivenUpsertHeaderSetOnTheFileApi()
    {
        var files = this.Storage.From(await this.NewBucket()).SetHeader("x-upsert", "true");
        await files.Upload(FirstContent, "file.bin");
        await files.Upload(SecondContent, "file.bin");
        (await files.DownloadAsync("file.bin")).Should().Equal(SecondContent, "the service replaces an existing file when the request carries x-upsert");
    }
}
