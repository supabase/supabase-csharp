using System;
using System.Text;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;
using Supabase.Storage.Exceptions;
using Supabase.Storage.FileBuckets.Common;

namespace Storage.Tests.FileBuckets.RemoveVersion;

/// <summary>
/// End-to-end tests for <c>RemoveVersionAsync</c> against the local stack, on a uniquely named versioned bucket
/// that <see cref="StorageE2EFixture"/> tears down.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class FileVersionRemovalTests : StorageE2EFixture
{
    [TestMethod]
    public async Task RemoveVersionAsync_ShouldDeleteAnOverwrittenVersionAndKeepTheCurrentOne()
    {
        var bucket = this.Storage.From(await this.NewBucket(new BucketUpsertOptions { VersioningStatus = BucketVersioningStatus.Enabled }));
        var name = $"{Guid.NewGuid()}.txt";
        await bucket.Upload(Encoding.UTF8.GetBytes("first version"), name);
        var overwritten = (await bucket.InfoAsync(name))!.Version;
        await bucket.Upload(Encoding.UTF8.GetBytes("second version"), name, new FileOptions { Upsert = true });
        var removed = await bucket.RemoveVersionAsync(name, overwritten);
        using (new AssertionScope())
        {
            removed!.Version.Should().Be(overwritten);
            (await bucket.InfoAsync(name))!.Version.Should().NotBe(overwritten, "the current version stays");
            (await FluentActions.Awaiting(() => bucket.GetVersionInfoAsync(name, overwritten))
                .Should().ThrowAsync<SupabaseStorageException>("the overwritten version is gone"))
                .Which.Reason.Should().Be(FailureHint.Reason.NotFound);
        }
    }

    [TestMethod]
    public async Task RemoveVersionAsync_ShouldReturnNull_GivenUnknownVersion()
    {
        var bucket = this.Storage.From(await this.NewBucket(new BucketUpsertOptions { VersioningStatus = BucketVersioningStatus.Enabled }));
        var name = $"{Guid.NewGuid()}.txt";
        await bucket.Upload(Encoding.UTF8.GetBytes("first version"), name);
        (await bucket.RemoveVersionAsync(name, Guid.NewGuid().ToString())).Should().BeNull();
    }
}
