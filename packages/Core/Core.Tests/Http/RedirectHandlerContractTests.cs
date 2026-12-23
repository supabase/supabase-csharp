using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Core.Http;
using Supabase.TestSupport;

namespace Core.Tests.Http;

/// <summary>Contract tests for <see cref="RedirectHandler"/> against a server that redirects every request to itself.</summary>
[TestClass]
[TestCategory("Contract")]
public class RedirectHandlerContractTests
{
    private readonly HttpListener server = new();
    private string url = null!;
    private int requests;

    [TestInitialize]
    public void TestInitialize()
    {
        this.url = $"http://localhost:{FreePort()}/";
        this.server.Prefixes.Add(this.url);
        this.server.Start();
        _ = Task.Run(this.RedirectEveryRequest);
    }

    [TestCleanup]
    public void TestCleanup() => this.server.Close();

    [TestMethod]
    public async Task GetAsync_ShouldReturnTheRedirect_GivenARedirectLoop()
    {
        using var client = DefaultHttpClientFactory.Create();
        using var response = await client.GetAsync(this.url);
        response.StatusCode.Should().Be(HttpStatusCode.Found);
        this.requests.Should().Be(51, "HttpClientHandler stops after 50 redirects too");
    }

    [TestMethod]
    public void GetAsync_ShouldComplete_GivenABlockingCallerAndASingleConnection()
    {
        using var handler = DefaultHttpClientFactory.CreateHandler(null);
        handler.MaxConnectionsPerServer = 1;
        using var client = new HttpClient(handler);
        BlockingCaller.Completes(() => client.GetAsync(this.url))
            .Should().BeTrue("each redirect frees its connection and never resumes on the caller's context");
    }

    private async Task RedirectEveryRequest()
    {
        while (this.server.IsListening)
        {
            var context = await this.server.GetContextAsync();
            this.requests++;
            context.Response.Redirect(this.url);
            context.Response.Close("moved"u8.ToArray(), false);
        }
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
