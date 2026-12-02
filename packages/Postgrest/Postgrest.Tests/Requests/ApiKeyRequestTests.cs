using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Postgrest.Tests.Requests;

/// <summary>
///     Where the project API key from <see cref="ClientOptions.Headers" /> travels on a table request: on the
///     <c>apikey</c> header, never in the query string, where PostgREST reads every parameter as a filter.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ApiKeyRequestTests
{
    private const string ApiKey = "project-key";

    private WireMockServer server = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.server.Given(Request.Create().UsingAnyMethod())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("[]"));
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    public async Task Get_ShouldSendTheApiKeyAsAHeaderOnly()
    {
        var client = new Client(this.server.Url!, new ClientOptions { Headers = new Dictionary<string, string> { { "apikey", ApiKey } } });
        await client.Table<Todo>().Get();
        var request = this.server.LogEntries.Single().RequestMessage!;
        using var scope = new AssertionScope();
        request.Query.Should().NotContainKey("apikey", "PostgREST reads every query parameter as a filter and rejects the key with PGRST100");
        request.Headers!["apikey"].Should().Equal([ApiKey], "the gateway reads the project API key from the apikey header");
    }
}
