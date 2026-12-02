using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Support;
using Supabase.Postgrest;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.TableSchema;

/// <summary>
///     The profile header each table request carries for a model whose <c>[Table]</c> names a schema: the schema a
///     client was derived for with <c>WithSchema</c> wins, then the schema of the table, then
///     <see cref="ClientOptions.Schema" />.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class TableSchemaRequestTests : RequestApprovalFixture
{
    [Table("stock", Schema = "inventory")]
    private sealed class Stock : BaseModel
    {
        [PrimaryKey("id", true)] public int Id { get; set; }
    }

    [Table("stock", Schema = "")]
    private sealed class UnscopedStock : BaseModel
    {
        [PrimaryKey("id", true)] public int Id { get; set; }
    }

    [Table("stock")]
    private sealed class PlainStock : BaseModel
    {
        [PrimaryKey("id", true)] public int Id { get; set; }
    }

    private Client ClientFor(string schema) => new(this.Client.BaseUrl, new ClientOptions { Schema = schema });

    [TestMethod]
    public async Task Get_ShouldReadFromTheSchemaOfTheTable()
    {
        await this.Client.Table<Stock>().Get();
        this.EmittedRequestHeader("Accept-Profile").Should().Be("inventory");
    }

    [TestMethod]
    public async Task Get_ShouldReadFromTheSchemaOfTheTable_GivenAClientSchemaSetAtConstruction()
    {
        await this.ClientFor("archive").Table<Stock>().Get();
        this.EmittedRequestHeader("Accept-Profile").Should().Be("inventory", "the schema of the table wins over the client default");
    }

    [TestMethod]
    public async Task Get_ShouldReadFromTheDerivedSchema_GivenAClientDerivedWithWithSchema()
    {
        await this.Client.WithSchema("archive").Table<Stock>().Get();
        this.EmittedRequestHeader("Accept-Profile").Should().Be("archive", "a schema chosen for a derived client wins over the schema of the table");
    }

    [TestMethod]
    public async Task Get_ShouldKeepTheDerivedSchema_GivenAClientDerivedAgainAfterWithSchema()
    {
        await this.Client.WithSchema("archive").WithAccessToken("token").Table<Stock>().Get();
        this.EmittedRequestHeader("Accept-Profile").Should().Be("archive");
    }

    [TestMethod]
    public async Task Get_ShouldReadFromTheClientSchema_GivenATableWithoutASchema()
    {
        await this.ClientFor("archive").Table<PlainStock>().Get();
        this.EmittedRequestHeader("Accept-Profile").Should().Be("archive");
    }

    [TestMethod]
    public async Task Get_ShouldReadFromTheClientSchema_GivenAnEmptyTableSchema()
    {
        await this.ClientFor("archive").Table<UnscopedStock>().Get();
        this.EmittedRequestHeader("Accept-Profile").Should().Be("archive");
    }

    [TestMethod]
    public async Task Count_ShouldCountInTheSchemaOfTheTable()
    {
        await this.Client.Table<Stock>().Count(CountType.Exact);
        this.EmittedRequestHeader("Accept-Profile").Should().Be("inventory");
    }

    [TestMethod]
    public async Task GetAsync_ShouldReadFromTheSchemaOfTheTable()
    {
        await this.Client.Table<Stock>().GetAsync(stock => stock.Id);
        this.EmittedRequestHeader("Accept-Profile").Should().Be("inventory");
    }

    [TestMethod]
    public async Task Insert_ShouldWriteToTheSchemaOfTheTable()
    {
        await this.Client.Table<Stock>().Insert(new Stock { Id = 1 });
        this.EmittedRequestHeader("Content-Profile").Should().Be("inventory");
    }

    [TestMethod]
    public async Task Delete_ShouldWriteToTheSchemaOfTheTable()
    {
        await this.Client.Table<Stock>().Filter("id", Operator.Equals, "1").Delete();
        this.EmittedRequestHeader("Content-Profile").Should().Be("inventory");
    }

    [TestMethod]
    public void ClientOptions_ShouldStayUnchanged_GivenATableWithASchema()
    {
        var client = this.ClientFor("archive");
        client.Table<Stock>();
        client.Options.Schema.Should().Be("archive");
    }
}
