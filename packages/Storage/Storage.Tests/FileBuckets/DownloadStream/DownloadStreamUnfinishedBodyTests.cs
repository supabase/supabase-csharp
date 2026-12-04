using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;
using Supabase.Storage.Exceptions;
using Supabase.Storage.FileBuckets.DownloadStream;
using Supabase.TestSupport;

namespace Storage.Tests.FileBuckets.DownloadStream;

/// <summary>
/// Contract tests for a download whose body is cut short.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class DownloadStreamUnfinishedBodyTests
{
    private const string Bucket = "videos";
    private const string ObjectPath = "movies/trailer.mp4";
    private const long DeclaredLength = 100;
    private static readonly string Head = $"HTTP/1.1 200 OK\r\nContent-Length: {DeclaredLength}\r\n\r\n";
    private const string PartialBody = "hello";
    private const long Cap = 4;
    private const string PreviousBody = "previous-body";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private TcpListener listener = null!;
    private Client client = null!;
    private TcpClient connection = null!;
    private NetworkStream wire = null!;
    private string directory = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        this.listener = new TcpListener(IPAddress.Loopback, 0);
        this.listener.Start();
        var port = ((IPEndPoint) this.listener.LocalEndpoint).Port;
        this.client = new Client($"http://127.0.0.1:{port}/storage/v1", new Dictionary<string, string> { { "Authorization", "Bearer service-role-key" } });
        this.directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())).FullName;
    }

    [TestCleanup]
    public void TestCleanup()
    {
        this.connection?.Dispose();
        this.listener.Stop();
        Directory.Delete(this.directory, true);
    }

    [TestMethod]
    public async Task DownloadStreamAsync_ShouldReturn_GivenOnlyTheHeadHasArrived()
    {
        using var download = await this.DownloadAfterSendingAsync(Head);
        download.ContentHeaders.ContentLength.Should().Be(DeclaredLength, "the call returns with the head and reads no byte of the body");
    }

    [TestMethod]
    public async Task Content_ShouldThrowHttpRequestException_GivenTheConnectionDrops()
    {
        using var download = await this.DownloadAfterSendingAsync(Head + PartialBody);
        using var reader = new StreamReader(download.Content);
        this.connection.Close();
        FluentActions.Invoking(() => reader.ReadToEnd()).Should().Throw<HttpRequestException>(
            "a dropped connection is a network error");
    }

    [TestMethod]
    public async Task ReadAsBytesAsync_ShouldThrow_GivenMoreBytesThanTheCap()
    {
        using var download = await this.DownloadAfterSendingAsync(Head + PartialBody);
        var thrown = await FluentActions.Awaiting(() => download.ReadAsBytesAsync(Cap)).Should().ThrowAsync<SupabaseStorageException>();
        using (new AssertionScope())
        {
            thrown.WithMessage($"*{Cap} bytes*");
            (await this.IsClosedAsync()).Should().BeTrue("the SDK stops reading and closes the connection once the cap is passed");
        }
    }

    [TestMethod]
    public async Task SaveAsync_ShouldLeaveTheFileAsItWas_GivenTheConnectionDrops()
    {
        var destination = await this.ExistingFileAsync();
        using var download = await this.DownloadAfterSendingAsync(Head + PartialBody);
        this.connection.Close();
        await FluentActions.Awaiting(() => download.SaveAsync(destination)).Should().ThrowAsync<HttpRequestException>();
        this.FilesInDirectory().Should().Equal(new Dictionary<string, string> { [destination] = PreviousBody },
            "the destination never holds a partial body and the temporary file is deleted");
    }

    [TestMethod]
    public async Task SaveAsync_ShouldCloseTheConnection_GivenCancellation()
    {
        using var download = await this.DownloadAfterSendingAsync(Head + PartialBody);
        using var cancellation = new CancellationTokenSource();
        var save = download.SaveAsync(Path.Combine(this.directory, "trailer.mp4"), cancellation.Token);
        cancellation.Cancel();
        await FluentActions.Awaiting(() => save).Should().ThrowAsync<OperationCanceledException>();
        (await this.IsClosedAsync()).Should().BeTrue("cancelling the read closes the connection");
    }

    [TestMethod]
    public async Task Content_ShouldCloseTheConnection_GivenOnlyTheContentIsDisposed()
    {
        var download = await this.DownloadAfterSendingAsync(Head + PartialBody);
        download.Content.Dispose();
        (await this.IsClosedAsync()).Should().BeTrue("a caller that disposes only the body stream, like an ASP.NET file result, still releases the connection");
    }

    [TestMethod]
    public async Task ReadAsBytesAsync_ShouldComplete_GivenACallerBlockingOnIt()
    {
        using var download = await this.DownloadAfterSendingAsync(Head);
        BlockingCaller.Completes(() => this.AfterSendingTheBody(download.ReadAsBytesAsync()))
            .Should().BeTrue("the SDK never resumes on the caller's synchronization context");
    }

    [TestMethod]
    public async Task SaveAsync_ShouldComplete_GivenACallerBlockingOnIt()
    {
        using var download = await this.DownloadAfterSendingAsync(Head);
        BlockingCaller.Completes(() => this.AfterSendingTheBody(download.SaveAsync(Path.Combine(this.directory, "trailer.mp4"))))
            .Should().BeTrue("the SDK never resumes on the caller's synchronization context");
    }

    private Task AfterSendingTheBody(Task reading)
    {
        this.wire.Write(new byte[DeclaredLength]);
        return reading;
    }

    private async Task<FileDownload> DownloadAfterSendingAsync(string response)
    {
        var download = this.client.From(Bucket).DownloadStreamAsync(ObjectPath);
        this.connection = await this.listener.AcceptTcpClientAsync();
        this.wire = this.connection.GetStream();
        await this.SkipRequestHeadAsync();
        await this.wire.WriteAsync(Encoding.ASCII.GetBytes(response));
        return await download.WaitAsync(Timeout);
    }

    private async Task SkipRequestHeadAsync()
    {
        using var reader = new StreamReader(this.wire, leaveOpen: true);
        var line = await reader.ReadLineAsync();
        while (!string.IsNullOrEmpty(line))
            line = await reader.ReadLineAsync();
    }

    private async Task<string> ExistingFileAsync()
    {
        var destination = Path.Combine(this.directory, "trailer.mp4");
        await File.WriteAllTextAsync(destination, PreviousBody);
        return destination;
    }

    private Dictionary<string, string> FilesInDirectory() =>
        Directory.GetFiles(this.directory).ToDictionary(file => file, File.ReadAllText);

    private async Task<bool> IsClosedAsync()
    {
        try
        {
            return await this.wire.ReadAsync(new byte[1]).AsTask().WaitAsync(Timeout) == 0;
        }
        catch (IOException)
        {
            return true;
        }
    }
}
