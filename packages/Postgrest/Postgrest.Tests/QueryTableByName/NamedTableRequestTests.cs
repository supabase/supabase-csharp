using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Postgrest;
using Supabase.Postgrest.Interfaces;
using Supabase.TestSupport;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Postgrest.Tests.QueryTableByName;

/// <summary>
///     A table opened by name sends its requests to that table, and the models it returns act on their rows in that
///     table, with the table's client options and headers, rather than in the table their <c>[Table]</c> names.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class NamedTableRequestTests
{
    private const string Archive = "shelf_items_archive";
    private const string ArchivePath = "/" + Archive;
    private const string Row = """{"code": "tea-1", "name": "green tea"}""";
    private const string FeatureCollection =
        """{"type": "FeatureCollection", "features": [{"type": "Feature", "geometry": null, "properties": """ + Row + "}]}";

    private WireMockServer server = null!;

    [TestInitialize]
    public void SetUp() => this.server = WireMockServer.Start();

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    public async Task Get_ShouldSendTheRequestToTheNamedTable()
    {
        this.RespondWith("[]");
        await this.Table().Get();
        this.LastRequest().Should().Be(new SentRequest("GET", ArchivePath, "anon-key", "Bearer user-token"));
    }

    [TestMethod]
    public async Task Get_ShouldAttachEachModelToTheNamedTable_GivenAnArrayOfRows()
    {
        this.RespondWith($"[{Row}]");
        await (await this.Table().Get()).Models.Single().Delete<ShelfItem>();
        this.LastRequest().Should().Be(new SentRequest("DELETE", ArchivePath, "anon-key", "Bearer user-token"),
            "a model read by name acts on its row in the table it was read from");
    }

    [TestMethod]
    public async Task Get_ShouldAttachTheModelToTheNamedTable_GivenASingleObject()
    {
        this.RespondWith(Row);
        await (await this.Table().Get()).Model!.Update<ShelfItem>();
        this.LastRequest().Should().Be(new SentRequest("PATCH", ArchivePath, "anon-key", "Bearer user-token"),
            "a model read by name acts on its row in the table it was read from");
    }

    [TestMethod]
    public async Task Get_ShouldAttachTheModelToTheUrlOfTheClient()
    {
        this.RespondWith(Row);
        (await this.Table().Get()).Model!.BaseUrl.Should().Be(this.server.Url,
            "the model's requests go to the API the table's requests went to");
    }

    [TestMethod]
    public async Task GetGeoJsonAsync_ShouldAttachThePropertiesToTheNamedTable()
    {
        this.RespondWith(FeatureCollection);
        await (await this.Table().GetGeoJsonAsync()).Features.Single().Properties.Delete<ShelfItem>();
        this.LastRequest().Should().Be(new SentRequest("DELETE", ArchivePath, "anon-key", "Bearer user-token"),
            "a feature's model acts on its row in the table it was read from, as a model from Get does");
    }

    [TestMethod]
    public async Task Attach_ShouldActOnTheNamedTable_GivenATableName()
    {
        this.RespondWith("[]");
        await this.Client().Attach(new ShelfItem { Code = "tea-1" }, Archive).Delete<ShelfItem>();
        this.LastRequest().Should().Be(new SentRequest("DELETE", ArchivePath, "anon-key", "Bearer user-token"),
            "a model attached with a table name acts on its row in that table, with the client's options and headers");
    }

    [TestMethod]
    public async Task Attach_ShouldKeepTheNamedTable_GivenAModelReadByName()
    {
        this.RespondWith(Row);
        var item = (await this.Table().Get()).Model!;
        await this.Client().Attach(item).Delete<ShelfItem>();
        this.LastRequest().Path.Should().Be(ArchivePath, "attaching a model to a client does not change the table its row is in");
    }

    [TestMethod]
    public void Get_ShouldNotResumeOnTheCallersContext()
    {
        this.RespondWith($"[{Row}]");
        BlockingCaller.Completes(() => this.Table().Get())
            .Should().BeTrue("a library call must not capture the caller's synchronization context");
    }

    private Client Client() =>
        new(this.server.Url!, new ClientOptions { Headers = new Dictionary<string, string> { ["apikey"] = "anon-key" } })
        {
            GetHeaders = () => new Dictionary<string, string> { ["Authorization"] = "Bearer user-token" }
        };

    private IPostgrestTable<ShelfItem> Table() => this.Client().From<ShelfItem>(Archive);

    private SentRequest LastRequest()
    {
        var request = this.server.LogEntries.Last().RequestMessage!;
        return new SentRequest(request.Method, request.Path, request.Headers!["apikey"].Single(), request.Headers!["Authorization"].Single());
    }

    private void RespondWith(string body) =>
        this.server.Given(Request.Create().WithPath(ArchivePath).UsingAnyMethod())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody(body));

    private sealed record SentRequest(string Method, string Path, string ApiKey, string Authorization);
}
