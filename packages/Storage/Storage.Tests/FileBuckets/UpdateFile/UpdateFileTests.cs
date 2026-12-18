using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Storage.Tests.FileBuckets.UpdateFile;

/// <summary>
/// End-to-end tests for <c>UpdateAsync</c> against the local stack: a file is uploaded, replaced with the default
/// options, and read back, on a uniquely named bucket that <see cref="StorageE2EFixture"/> tears down.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class UpdateFileTests : StorageE2EFixture
{
    [TestMethod]
    public async Task UpdateAsync_ShouldReplaceTheBytes_GivenAnExistingFile()
    {
        var bucketId = await this.NewBucket();
        var name = $"{Guid.NewGuid()}.txt";
        var replacement = Encoding.UTF8.GetBytes("replacement body");
        await this.Storage.From(bucketId).Upload(Encoding.UTF8.GetBytes("first body"), name);

        await this.Storage.From(bucketId).UpdateAsync(replacement, name);

        (await this.Storage.From(bucketId).DownloadAsync(name)).Should().Equal(replacement);
    }

    [TestMethod]
    public async Task UpdateAsync_ShouldStoreTheContentTypeOfTheExtension_GivenAnExistingFile()
    {
        var bucketId = await this.NewBucket();
        var name = $"{Guid.NewGuid()}.png";
        await this.Storage.From(bucketId).Upload(new byte[] { 0x1 }, name);

        await this.Storage.From(bucketId).UpdateAsync(new byte[] { 0x2 }, name);

        (await this.Storage.From(bucketId).InfoAsync(name))!.ContentType.Should().Be("image/png");
    }

    [TestMethod]
    public async Task UpdateAsync_ShouldReplaceWithTheLocalFile_GivenAnExistingFile()
    {
        var bucketId = await this.NewBucket();
        var name = $"{Guid.NewGuid()}.txt";
        var replacement = Encoding.UTF8.GetBytes("replacement file");
        await this.Storage.From(bucketId).Upload(Encoding.UTF8.GetBytes("first file"), name);
        var localPath = Path.Combine(Path.GetTempPath(), name);
        File.WriteAllBytes(localPath, replacement);

        try
        {
            await this.Storage.From(bucketId).UpdateAsync(localPath, name);
        }
        finally
        {
            File.Delete(localPath);
        }

        (await this.Storage.From(bucketId).DownloadAsync(name)).Should().Equal(replacement);
    }
}
