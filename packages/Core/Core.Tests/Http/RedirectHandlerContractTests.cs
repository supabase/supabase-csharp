using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Core.Http;

namespace Core.Tests.Http;

/// <summary>Contract tests for the redirects a client from <see cref="DefaultHttpClientFactory"/> follows.</summary>
[TestClass]
[TestCategory("Contract")]
public class RedirectHandlerContractTests
{
    [TestMethod]
    public async Task GetAsync_ShouldReturnTheRedirect_GivenARedirectLoop()
    {
        using var server = new HttpListener();
        var url = $"http://localhost:{FreePort()}/";
        server.Prefixes.Add(url);
        server.Start();
        var requests = 0;
        _ = Task.Run(async () =>
        {
            while (server.IsListening)
            {
                var context = await server.GetContextAsync();
                requests++;
                context.Response.Redirect(url);
                context.Response.Close();
            }
        });
        using var client = DefaultHttpClientFactory.Create();
        using var response = await client.GetAsync(url);
        response.StatusCode.Should().Be(HttpStatusCode.Found);
        requests.Should().Be(51, "HttpClientHandler stops after 50 redirects too");
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
