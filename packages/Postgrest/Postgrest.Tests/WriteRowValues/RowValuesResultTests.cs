using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Postgrest.Tests.WriteRowValues;

/// <summary>
///     What a write from row values hands back: the rows the server returns, and the failure mapping.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class RowValuesResultTests
{
    private const string WrittenRow = """[{"id":"7c9e6679-7425-40de-944b-e07fc1f90ae7","string_value":"a","bool_value":false}]""";

    private const string DuplicateBody =
        """{"code":"23505","details":"Key (unique_value)=(a) already exists.","hint":null,"message":"duplicate key value violates unique constraint \"kitchen_sink_unique_value_key\""}""";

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

    private void RespondWith(int status, string body) =>
        this.server.Given(Request.Create().UsingAnyMethod()).RespondWith(Response.Create().WithStatusCode(status)
            .WithHeader("Content-Type", "application/json").WithBody(body));

    private static SinkValues Values(string stringValue) => new(new System.Collections.Generic.Dictionary<string, object?> { ["string_value"] = stringValue });

    [TestMethod]
    public async Task InsertAsync_ShouldHandBackTheWrittenRows()
    {
        this.RespondWith(201, WrittenRow);
        (await this.client.Table<SinkRow>().InsertAsync(Values("a"))).Models.Single().BoolValue.Should().BeFalse();
    }

    [TestMethod]
    public async Task UpdateAsync_ShouldHandBackTheWrittenRows()
    {
        this.RespondWith(200, WrittenRow);
        (await this.client.Table<SinkRow>().UpdateAsync(Values("a"))).Models.Single().StringValue.Should().Be("a");
    }

    [TestMethod]
    public async Task InsertAsync_ShouldThrowUniquenessViolation_GivenADuplicateKey()
    {
        this.RespondWith(409, DuplicateBody);
        (await this.client.Table<SinkRow>().Invoking(table => table.InsertAsync(Values("a")))
            .Should().ThrowAsync<PostgrestException>()).Which.Reason.Should().Be(FailureHint.Reason.UniquenessViolation);
    }
}
