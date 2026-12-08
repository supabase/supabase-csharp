using System;
using System.Text;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;
using Supabase.Storage.Exceptions;
using Supabase.Storage.FileBuckets.Common;

namespace Storage.Tests.FileBuckets.DownloadVersion;

/// <summary>
/// End-to-end tests for <c>DownloadVersionAsync</c> against the local stack, on a uniquely named private bucket
/// that <see cref="StorageE2EFixture"/> tears down.
/// </summary>
#pragma warning disable CS0618
[TestClass]
[TestCategory("E2E")]
public class FileVersionDownloadTests : StorageE2EFixture
{
    [TestMethod]
    public async Task DownloadVersionAsync_ShouldReturnTheBytesOfThatVersionUntilItIsOverwritten()
    {
        var bucket = this.Storage.From(await this.NewBucket());
        var name = $"{Guid.NewGuid()}.txt";
        var original = Encoding.UTF8.GetBytes("first version");
        await bucket.Upload(original, name);
        var version = (await bucket.InfoAsync(name))!.Version;
        (await bucket.DownloadVersionAsync(name, version)).Should().Equal(original);
        await bucket.Upload(Encoding.UTF8.GetBytes("second version"), name, new FileOptions { Upsert = true });
        (await FluentActions.Awaiting(() => bucket.DownloadVersionAsync(name, version))
            .Should().ThrowAsync<SupabaseStorageException>("an unversioned bucket keeps no copy of an overwritten version"))
            .Which.Reason.Should().Be(FailureHint.Reason.NotFound);
    }

    [TestMethod]
    public async Task DownloadVersionAsync_ShouldKeepReturningAnOverwrittenVersion_GivenAVersionedBucket()
    {
        var bucket = this.Storage.From(await this.NewBucket(new BucketUpsertOptions { VersioningStatus = BucketVersioningStatus.Enabled }));
        var name = $"{Guid.NewGuid()}.txt";
        var original = Encoding.UTF8.GetBytes("first version");
        await bucket.Upload(original, name);
        var version = (await bucket.InfoAsync(name))!.Version;
        await bucket.Upload(Encoding.UTF8.GetBytes("second version"), name, new FileOptions { Upsert = true });
        (await bucket.DownloadVersionAsync(name, version)).Should().Equal(original);
    }
}
#pragma warning restore CS0618
