using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage.FileBuckets.Common;
using FileOptions = Supabase.Storage.FileOptions;

namespace Storage.Tests.FileBuckets.ProgressReporting;

/// <summary>
/// End-to-end tests for transfer progress against the local stack, on a uniquely named private bucket that
/// <see cref="StorageE2EFixture"/> tears down.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class TransferProgressTests : StorageE2EFixture
{
    private const int PayloadSize = 1_000_000;

    private readonly List<TransferProgress> reports = new();

    [TestMethod]
    public async Task Upload_ShouldEndWithEveryByteSent_GivenAProgressCallback()
    {
        var bucket = this.Storage.From(await this.NewBucket());
        var options = new FileOptions { Progress = ProgressRecording.Into(this.reports) };
        await bucket.Upload(Payload(), $"{Guid.NewGuid()}.bin", options);
        this.ReportsShouldEndWithTheWholeObject();
    }

    [TestMethod]
    public async Task Download_ShouldEndWithEveryByteReceived_GivenAProgressCallback()
    {
        var bucket = this.Storage.From(await this.NewBucket());
        var name = $"{Guid.NewGuid()}.bin";
        await bucket.Upload(Payload(), name);
        var downloaded = await bucket.DownloadAsync(name, new DownloadRequestOptions { Progress = ProgressRecording.Into(this.reports) });
        using (new AssertionScope())
        {
            downloaded.Should().HaveCount(PayloadSize);
            this.ReportsShouldEndWithTheWholeObject();
        }
    }

    [TestMethod]
    public async Task DownloadStreamAsync_ShouldEndWithEveryByteRead_GivenAProgressCallback()
    {
        var bucket = this.Storage.From(await this.NewBucket());
        var name = $"{Guid.NewGuid()}.bin";
        await bucket.Upload(Payload(), name);
        using var download = await bucket.DownloadStreamAsync(name, new DownloadRequestOptions { Progress = ProgressRecording.Into(this.reports) });
        await download.ReadAsBytesAsync();
        this.ReportsShouldEndWithTheWholeObject();
    }

    private void ReportsShouldEndWithTheWholeObject()
    {
        using (new AssertionScope())
        {
            this.reports.Should().NotBeEmpty();
            this.reports.Select(report => report.BytesTransferred).Should().BeInAscendingOrder("bytes moved never decrease within one transfer");
            this.reports.Should().OnlyContain(report => report.TotalBytes == PayloadSize);
            this.reports[^1].BytesTransferred.Should().Be(PayloadSize, "the last report counts every byte");
        }
    }

    private static byte[] Payload()
    {
        var payload = new byte[PayloadSize];
        new Random(7).NextBytes(payload);
        return payload;
    }
}
