#region

using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

#endregion

namespace Gotrue.Tests.Network;

/// <summary>
///     <c>NetworkStatus.StartAsync</c> pings the given URL and reports the result to the client it is attached to.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class NetworkStatusStartContractTests
{
    [TestMethod]
    public async Task Start_ShouldMarkTheClientOnline_GivenAReachablePingUrl()
    {
        using var server = new MockGotrueServer();
        server.Given(Request.Create().WithPath("/ping").UsingGet()).RespondWith(Response.Create().WithStatusCode(200));
        var client = new Client(new ClientOptions { Url = server.Url }) { Online = false };
        var status = new NetworkStatus { Client = client };
        var online = await status.StartAsync($"{server.Url}/ping");
        using var scope = new AssertionScope();
        online.Should().BeTrue();
        client.Online.Should().BeTrue();
        server.VerifySingleReceivedRequest().WithPath("/ping");
    }
}
