using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Postgrest.Tests.WithSchema;

/// <summary>
///     The requests a client derived with <see cref="Client.WithSchema" /> sends: the selected schema travels as
///     <c>Accept-Profile</c> on a read and <c>Content-Profile</c> on a function call, the headers of the client it came
///     from travel with it, that client keeps its own schema and headers, and PostgREST's PGRST106 answer maps to
///     <see cref="FailureHint.Reason.InvalidSchema" />.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class WithSchemaRequestTests
{
    private const string OriginalSchema = "public";
    private const string SelectedSchema = "personal";

    private WireMockServer server = null!;
    private Client client = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.server.Given(Request.Create().UsingAnyMethod())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("[]"));
        this.client = new Client(this.server.Url!, new ClientOptions { Schema = OriginalSchema });
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    public async Task Get_ShouldSendTheSelectedSchemaAsAcceptProfile()
    {
        await this.client.WithSchema(SelectedSchema).Table<Todo>().Get();
        this.SingleHeader("Accept-Profile").Should().Be(SelectedSchema, "PostgREST selects the schema of a read from Accept-Profile");
    }

    [TestMethod]
    public async Task Rpc_ShouldSendTheSelectedSchemaAsContentProfile()
    {
        await this.client.WithSchema(SelectedSchema).Rpc("get_status", null);
        this.SingleHeader("Content-Profile").Should().Be(SelectedSchema, "PostgREST selects the schema of a function call sent as POST from Content-Profile");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheOriginalSchema_GivenAClientWasDerivedFromIt()
    {
        this.client.WithSchema(SelectedSchema);
        await this.client.Table<Todo>().Get();
        this.SingleHeader("Accept-Profile").Should().Be(OriginalSchema, "deriving a client never changes the client it came from");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheDynamicHeadersOfTheOriginalClient()
    {
        this.client.GetHeaders = () => new Dictionary<string, string> { { "apikey", "project-key" } };
        await this.client.WithSchema(SelectedSchema).Table<Todo>().Get();
        this.SingleHeader("apikey").Should().Be("project-key", "the derived client keeps the headers callback, so the API key and session token keep travelling");
    }

    [TestMethod]
    public async Task Get_ShouldNotSendHeadersAddedToTheDerivedClient_GivenTheOriginalClient()
    {
        var derived = this.client.WithSchema(SelectedSchema);
        derived.Options.Headers["X-Derived"] = "only-derived";
        await this.client.Table<Todo>().Get();
        this.server.LogEntries.Single().RequestMessage!.Headers.Should().NotContainKey("X-Derived", "the two clients own separate options");
    }

    [TestMethod]
    public async Task Get_ShouldThrowInvalidSchema_GivenTheSchemaIsNotExposed()
    {
        this.server.Reset();
        this.server.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(406).WithHeader("Content-Type", "application/json")
                .WithBody("""{"code":"PGRST106","details":null,"hint":"Only the following schemas are exposed: public, personal","message":"Invalid schema: private"}"""));
        var act = () => this.client.WithSchema("private").Table<Todo>().Get();
        (await act.Should().ThrowAsync<PostgrestException>()).Which.Reason
            .Should().Be(FailureHint.Reason.InvalidSchema, "PostgREST reports a schema outside db-schemas as PGRST106");
    }

    private string SingleHeader(string name) =>
        this.server.LogEntries.Single().RequestMessage!.Headers![name].Single();
}
