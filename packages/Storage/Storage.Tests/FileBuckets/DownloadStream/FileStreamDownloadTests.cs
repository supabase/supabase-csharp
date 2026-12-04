using System;
using System.Text;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage.Exceptions;

namespace Storage.Tests.FileBuckets.DownloadStream;

/// <summary>
/// End-to-end tests for <c>DownloadStreamAsync</c> against the local stack, on a uniquely named private bucket
/// that <see cref="StorageE2EFixture"/> tears down.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class FileStreamDownloadTests : StorageE2EFixture
{
    [TestMethod]
    public async Task DownloadStreamAsync_ShouldStreamTheUploadedBytes()
    {
        var bucket = this.Storage.From(await this.NewBucket());
        var name = $"{Guid.NewGuid()}.txt";
        var uploaded = Encoding.UTF8.GetBytes("streamed body");
        await bucket.Upload(uploaded, name);
        using var download = await bucket.DownloadStreamAsync(name);
        (await download.ReadAsBytesAsync()).Should().Equal(uploaded);
    }

    [TestMethod]
    public async Task DownloadStreamAsync_ShouldThrowNotFound_GivenAMissingObject()
    {
        var bucket = this.Storage.From(await this.NewBucket());
        (await FluentActions.Awaiting(() => bucket.DownloadStreamAsync($"{Guid.NewGuid()}.txt"))
            .Should().ThrowAsync<SupabaseStorageException>())
            .Which.Reason.Should().Be(FailureHint.Reason.NotFound);
    }
}
