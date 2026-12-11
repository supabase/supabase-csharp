using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Postgrest;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;
using WireMock.Matchers;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Postgrest.Tests.Responses;

/// <summary>
///     The default client asks for a gzip-compressed response and decodes it, so the platform bills
///     the compressed size, as it does for supabase-js through <c>fetch</c>.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class CompressedResponseTests
{
    private WireMockServer server = null!;
    private Client client = null!;

    [Table("todos")]
    private class Todo : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }
        [Column("name")] public string? Name { get; set; }
    }

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.client = new Client(this.server.Url!, new ClientOptions());
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    public async Task Get_ShouldDecodeTheModels_GivenTheServerGzipsTheResponse()
    {
        this.server.Given(Request.Create().WithPath("/todos").UsingGet()
                .WithHeader("Accept-Encoding", new WildcardMatcher("*gzip*")))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithHeader("Content-Encoding", "gzip")
                .WithBody(Gzip("[{\"id\":1,\"name\":\"walk the dog\"}]")));

        var response = await this.client.Table<Todo>().Get();

        response.Models.Should().ContainSingle().Which.Name.Should().Be("walk the dog");
    }

    private static byte[] Gzip(string body)
    {
        using var compressed = new MemoryStream();
        using (var gzip = new GZipStream(compressed, CompressionLevel.Fastest))
            gzip.Write(Encoding.UTF8.GetBytes(body));
        return compressed.ToArray();
    }
}
