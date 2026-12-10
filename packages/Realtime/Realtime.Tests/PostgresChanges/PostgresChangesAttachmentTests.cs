using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Realtime.Tests.Models;
using Realtime.Tests.Support;
using Supabase.Realtime.PostgresChanges;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Realtime.Tests.PostgresChanges;

/// <summary>
///     The models of a postgres_changes event act on their row in the table the change happened in, which can be a
///     table other than the one the model's <c>[Table]</c> names, such as a table opened by name. A change that
///     carries no table falls back to the model's own table.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class PostgresChangesAttachmentTests
{
    private WireMockServer server = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.server.Given(Request.Create().UsingAnyMethod())
            .RespondWith(Response.Create().WithStatusCode(204));
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    public async Task Model_ShouldActOnTheTableOfTheChange()
    {
        await this.Change("ArchivedTodoUpdate.json").Model<Todo>()!.Delete<Todo>();
        this.LastPath().Should().Be("/todos_archive", "the record is a row of the table the change happened in");
    }

    [TestMethod]
    public async Task OldModel_ShouldActOnTheTableOfTheChange()
    {
        await this.Change("ArchivedTodoUpdate.json").OldModel<Todo>()!.Delete<Todo>();
        this.LastPath().Should().Be("/todos_archive", "the old record is a row of the table the change happened in");
    }

    [TestMethod]
    public async Task Model_ShouldActOnTheModelTable_GivenAChangeWithoutATable()
    {
        await this.Change("TodoUpdateWithoutTable.json").Model<Todo>()!.Delete<Todo>();
        this.LastPath().Should().Be("/todos", "without the table of the change, the model's [Table] is the best guess");
    }

    [TestMethod]
    public async Task OldModel_ShouldActOnTheModelTable_GivenAChangeWithoutATable()
    {
        await this.Change("TodoUpdateWithoutTable.json").OldModel<Todo>()!.Delete<Todo>();
        this.LastPath().Should().Be("/todos", "without the table of the change, the model's [Table] is the best guess");
    }

    private PostgresChangesResponse Change(string file)
    {
        var json = DataFile.Read("PostgresChanges", file);
        var settings = Wire.Settings();
        var response = JsonSerializer.Deserialize<PostgresChangesResponse>(json, settings)!;
        response.Json = json;
        response.SerializerSettings = settings;
        response.PostgrestClient = new Supabase.Postgrest.Client(this.server.Url!);
        return response;
    }

    private string LastPath() => this.server.LogEntries.Last().RequestMessage!.Path;
}
