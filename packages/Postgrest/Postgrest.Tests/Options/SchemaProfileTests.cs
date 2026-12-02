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
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.Options;

/// <summary>
///     Which profile header carries the configured <see cref="ClientOptions.Schema" /> on a count: PostgREST reads the
///     schema of a <c>HEAD</c> request from <c>Accept-Profile</c>, as it does for a <c>GET</c>.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class SchemaProfileTests
{
    private const string Schema = "personal";

    private WireMockServer server = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.server.Given(Request.Create().UsingHead())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Range", "0-0/1"));
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    public async Task Count_ShouldSendTheSchemaAsAcceptProfile()
    {
        await new Client(this.server.Url!, new ClientOptions { Schema = Schema }).Table<Todo>().Count(CountType.Exact);
        var headers = this.server.LogEntries.Single().RequestMessage!.Headers!;
        using var scope = new AssertionScope();
        headers.Should().ContainKey("Accept-Profile").WhoseValue.Should().Equal([Schema], "PostgREST selects the schema of a HEAD request from Accept-Profile");
        headers.Should().NotContainKey("Content-Profile", "PostgREST ignores Content-Profile on a HEAD request and falls back to the default schema");
    }
}
