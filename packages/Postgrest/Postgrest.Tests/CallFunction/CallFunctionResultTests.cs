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
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.CallFunction;

/// <summary>
///     What a chained function call hands back for each answer the server gives: hydrated rows, a row count read
///     from <c>Content-Range</c>, the single-row cardinality rules and the failure mapping.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class CallFunctionResultTests
{
    private const string TwoRows = """[{"username":"supabot"},{"username":"awailas"}]""";
    private const string OneRow = """[{"username":"supabot"}]""";
    private const string OneObject = """{"username":"supabot"}""";

    private const string NoRowBody =
        """{"code":"PGRST116","details":"The result contains 0 rows","hint":null,"message":"Cannot coerce the result to a single JSON object"}""";

    private const string UnknownFunctionBody =
        """{"code":"PGRST202","details":null,"hint":null,"message":"Could not find the function public.nope in the schema cache"}""";

    private WireMockServer server = null!;
    private Client client = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.client = new Client(this.server.Url!, new ClientOptions());
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    private void RespondWith(int status, string body, string? contentRange = null)
    {
        var response = Response.Create().WithStatusCode(status).WithHeader("Content-Type", "application/json").WithBody(body);
        this.server.Given(Request.Create().UsingAnyMethod())
            .RespondWith(contentRange == null ? response : response.WithHeader("Content-Range", contentRange));
    }

    [TestMethod]
    public async Task Get_ShouldAttachEachRowToTheUrlOfTheClient()
    {
        this.RespondWith(200, OneRow);
        (await this.client.CallFunction<User>("f").Get()).Model!.BaseUrl.Should().Be(this.server.Url,
            "a row a function returns updates and deletes through its table at the client's URL, not under rpc/f");
    }

    [TestMethod]
    public async Task Get_ShouldHydrateTheRows()
    {
        this.RespondWith(200, TwoRows);
        (await this.client.CallFunction<User>("f").Get()).Models.Select(user => user.Username)
            .Should().Equal("supabot", "awailas");
    }

    [TestMethod]
    public async Task Single_ShouldReturnTheRow_GivenOneRow()
    {
        this.RespondWith(200, OneRow);
        (await this.client.CallFunction<User>("f").Single())!.Username.Should().Be("supabot");
    }

    [TestMethod]
    public async Task Single_ShouldReturnNull_GivenNoRow()
    {
        this.RespondWith(200, "[]");
        (await this.client.CallFunction<User>("f").Single()).Should().BeNull();
    }

    [TestMethod]
    public async Task Single_ShouldThrowNotAcceptable_GivenSeveralRows()
    {
        this.RespondWith(200, TwoRows);
        var act = () => this.client.CallFunction<User>("f").Single();
        (await act.Should().ThrowAsync<PostgrestException>()).WithMessage("The query matched 2 rows when at most one was expected.")
            .Which.StatusCode.Should().Be(406);
    }

    [TestMethod]
    public async Task SingleOrThrowAsync_ShouldReturnTheRow_GivenAnObject()
    {
        this.RespondWith(200, OneObject);
        (await this.client.CallFunction<User>("f").SingleOrThrowAsync()).Username.Should().Be("supabot");
    }

    [TestMethod]
    public async Task SingleOrThrowAsync_ShouldThrowUnexpectedRowCount_GivenPgrst116()
    {
        this.RespondWith(406, NoRowBody);
        var act = () => this.client.CallFunction<User>("f").SingleOrThrowAsync();
        (await act.Should().ThrowAsync<PostgrestException>()).Which.Reason.Should().Be(FailureHint.Reason.UnexpectedRowCount);
    }

    [TestMethod]
    public async Task SingleOrThrowAsync_ShouldThrowUnexpectedRowCount_GivenSuccessWithoutRow()
    {
        this.RespondWith(200, "[]");
        var act = () => this.client.CallFunction<User>("f").SingleOrThrowAsync();
        (await act.Should().ThrowAsync<PostgrestException>()).WithMessage("The query matched 0 rows when exactly one was expected.").Which.Reason.Should().Be(FailureHint.Reason.UnexpectedRowCount);
    }

    [TestMethod]
    public async Task Count_ShouldReadTheTotalFromContentRange()
    {
        this.RespondWith(206, "[]", "*/7");
        (await this.client.CallFunction<User>("f").Count(CountType.Exact)).Should().Be(7);
    }

    [TestMethod]
    public async Task Count_ShouldAskForNoRows()
    {
        this.RespondWith(206, "[]", "*/7");
        await this.client.CallFunction<User>("f").Count(CountType.Exact);
        var request = this.server.LogEntries.Single().RequestMessage!;
        (request.Url, request.Headers!["Prefer"].Single()).Should().Match<(string, string)>(
            sent => sent.Item1.EndsWith("?limit=0") && sent.Item2 == "count=exact");
    }

    [TestMethod]
    public async Task Get_ShouldThrowTheServerFailure_GivenAnUnknownFunction()
    {
        this.RespondWith(404, UnknownFunctionBody);
        var act = () => this.client.CallFunction<User>("nope").Get();
        (await act.Should().ThrowAsync<PostgrestException>()).Which.StatusCode.Should().Be(404);
    }

    [TestMethod]
    public async Task Get_ShouldClearThePendingQuery_GivenAnEarlierTerminal()
    {
        this.RespondWith(200, "[]");
        var call = this.client.CallFunction<User>("f").Filter("username", Operator.Equals, "supabot");
        await call.Get();
        await call.Get();
        this.server.LogEntries.Last().RequestMessage!.Url.Should().NotContain("username=");
    }
}
