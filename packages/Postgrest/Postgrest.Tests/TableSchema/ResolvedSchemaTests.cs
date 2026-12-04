using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Postgrest;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;

namespace Postgrest.Tests.TableSchema;

/// <summary>
///     The schema a table reports, which is the schema every request on it targets.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class ResolvedSchemaTests
{
    private const string BaseUrl = "http://localhost/rest/v1";

    [Table("stock", Schema = "inventory")]
    private sealed class Stock : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }
    }

    [Table("stock")]
    private sealed class PlainStock : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }
    }

    private static IPostgrestClient ClientFor(string schema) => new Client(BaseUrl, new ClientOptions { Schema = schema });

    [TestMethod]
    public void Schema_ShouldBeTheSchemaOfTheTable() =>
        ClientFor("archive").Table<Stock>().Schema.Should().Be("inventory");

    [TestMethod]
    public void Schema_ShouldBeTheDerivedSchema_GivenAClientDerivedWithWithSchema() =>
        ClientFor("public").WithSchema("archive").Table<Stock>().Schema.Should().Be("archive");

    [TestMethod]
    public void Schema_ShouldBeTheClientSchema_GivenATableWithoutASchema() =>
        ClientFor("archive").Table<PlainStock>().Schema.Should().Be("archive");
}
