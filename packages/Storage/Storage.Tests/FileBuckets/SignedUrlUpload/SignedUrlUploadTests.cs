using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Storage.Tests.FileBuckets.SignedUrlUpload;

/// <summary>
/// End-to-end tests for <c>UploadToSignedUrlAsync</c> against the local stack: the service key signs the upload and the
/// anon key sends the file, on a uniquely named private bucket that <see cref="StorageE2EFixture"/> tears down.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class SignedUrlUploadTests : StorageE2EFixture
{
    [TestMethod]
    public async Task UploadToSignedUrlAsync_ShouldStoreTheBytes()
    {
        var bucketId = await this.NewBucket();
        var name = $"{Guid.NewGuid()}.txt";
        var uploaded = Encoding.UTF8.GetBytes("signed upload body");
        var signedUrl = await this.Storage.From(bucketId).CreateUploadSignedUrlAsync(name);

        await this.PublicStorage.From(bucketId).UploadToSignedUrlAsync(uploaded, signedUrl);

        (await this.Storage.From(bucketId).Download(name, (EventHandler<float>?) null)).Should().Equal(uploaded);
    }

    [TestMethod]
    public async Task UploadToSignedUrlAsync_ShouldStoreTheLocalFile()
    {
        var bucketId = await this.NewBucket();
        var name = $"{Guid.NewGuid()}.txt";
        var uploaded = Encoding.UTF8.GetBytes("signed upload file");
        var signedUrl = await this.Storage.From(bucketId).CreateUploadSignedUrlAsync(name);
        var localPath = Path.Combine(Path.GetTempPath(), name);
        File.WriteAllBytes(localPath, uploaded);

        try
        {
            await this.PublicStorage.From(bucketId).UploadToSignedUrlAsync(localPath, signedUrl);
        }
        finally
        {
            File.Delete(localPath);
        }

        (await this.Storage.From(bucketId).Download(name, (EventHandler<float>?) null)).Should().Equal(uploaded);
    }
}
