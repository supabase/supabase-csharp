using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Postgrest;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;
using WireMock.ResponseBuilders;
using WireMock.Server;
using static WireMock.RequestBuilders.Request;

namespace Postgrest.Tests.EmbedRelatedRows;

/// <summary>
///     A <c>[Reference]</c> embeds its related rows in reads only: inserts and updates return the written row
///     without the embed, so the request's <c>select</c> stays <c>*</c>.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ReferenceWriteRequestTests
{
    private WireMockServer server = null!;
    private Client client = null!;

    [Table("author")]
    private sealed class Author : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }
    }

    [Table("book")]
    private sealed class Book : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }

        [Reference(typeof(Author))] public Author? Author { get; set; }
    }

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.server.Given(Create().WithPath("/book"))
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json")
                .WithBody("[{\"id\":1}]"));
        this.client = new Client(this.server.Url!, new ClientOptions());
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    public async Task Insert_ShouldNotEmbedTheReference()
    {
        await this.client.Table<Book>().Insert(new Book { Id = 1 });
        this.SentSelect().Should().Be("*");
    }

    [TestMethod]
    public async Task Update_ShouldNotEmbedTheReference()
    {
        await this.client.Table<Book>().Update(new Book { Id = 1 });
        this.SentSelect().Should().Be("*");
    }

    private string SentSelect() => this.server.LogEntries.Single().RequestMessage!.Query!["select"].Single();
}
