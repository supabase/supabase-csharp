using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Postgrest;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Exceptions;
using Supabase.Postgrest.Models;
using Supabase.TestSupport;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Postgrest.Tests.ReadProjection;

/// <summary>
///     What a read narrowed to a selection hands back for the rows the server answers: the selection applied to
///     each row, whatever value it builds, and the failure mapping.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ProjectionResultTests
{
    private const string BookWithAuthor =
        """[{"id":7,"title":"Dune","pages":412,"rating":4,"authors":{"id":3,"name":"Frank Herbert"},"reviews":[{"id":1},{"id":2}]}]""";

    private const string BookWithoutAuthor = """[{"id":8,"title":"Anonymous","pages":90,"authors":null,"reviews":[]}]""";

    private const string BookWithoutReviews = """[{"id":9,"title":"Draft","pages":1,"authors":null,"reviews":null}]""";

    private const string UnknownColumnBody =
        """{"code":"42703","details":null,"hint":null,"message":"column books.nope does not exist"}""";

    private WireMockServer server = null!;
    private Client client = null!;

    [Table("authors")]
    private sealed class Author : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }
        [Column("name")] public string? Name { get; set; }
    }

    [Table("reviews")]
    private sealed class Review : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }
    }

    [Table("books")]
    private sealed class Book : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }
        [Column("title")] public string? Title { get; set; }
        [Column("pages")] public int Pages { get; set; }
        [Column("rating")] public int? Rating { get; set; }
        [Reference(typeof(Author), includeInQuery: false)] public Author? Author { get; set; }
        [Reference(typeof(Review), includeInQuery: false)] public List<Review> Reviews { get; set; } = new();
    }

    private sealed record Card(string? Title, long Pages);

    private sealed class Label
    {
        public string? Text { get; set; }
        public int Length;
    }

    private struct Size
    {
        public int Pages { get; set; }
    }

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

    private Task<IReadOnlyList<TResult>> Books<TResult>(System.Linq.Expressions.Expression<System.Func<Book, TResult>> selection) =>
        this.client.Table<Book>().GetAsync(selection);

    [TestMethod]
    public async Task GetAsync_ShouldBuildAnAnonymousValuePerRow()
    {
        this.RespondWith(200, BookWithAuthor);
        (await this.Books(book => new { book.Id, book.Title })).Should().Equal(new { Id = 7, Title = (string?) "Dune" });
    }

    [TestMethod]
    public async Task GetAsync_ShouldReturnNoValue_GivenNoRow()
    {
        this.RespondWith(200, "[]");
        (await this.Books(book => book.Id)).Should().BeEmpty();
    }

    [TestMethod]
    public async Task GetAsync_ShouldConvertTheArguments_GivenARecordConstructor()
    {
        this.RespondWith(200, BookWithAuthor);
        (await this.Books(book => new Card(book.Title, book.Pages))).Should().Equal(new Card("Dune", 412));
    }

    [TestMethod]
    public async Task GetAsync_ShouldAssignPropertiesAndFields_GivenAnObjectInitializer()
    {
        this.RespondWith(200, BookWithAuthor);
        (await this.Books(book => new Label { Text = book.Title, Length = book.Pages }))
            .Should().ContainSingle().Which.Should().BeEquivalentTo(new { Text = "Dune", Length = 412 });
    }

    [TestMethod]
    public async Task GetAsync_ShouldAssignTheMembersOfAStruct_GivenAnObjectInitializer()
    {
        this.RespondWith(200, BookWithAuthor);
        (await this.Books(book => new Size { Pages = book.Pages })).Should().Equal(new Size { Pages = 412 });
    }

    [TestMethod]
    public async Task GetAsync_ShouldFillTheArray_GivenAnArray()
    {
        this.RespondWith(200, BookWithAuthor);
        (await this.Books(book => new object?[] { book.Id, book.Title })).Should().ContainSingle()
            .Which.Should().Equal(7, "Dune");
    }

    [TestMethod]
    public async Task GetAsync_ShouldKeepConstantsCapturedAndStaticValues()
    {
        var shelf = "fiction";
        this.RespondWith(200, BookWithAuthor);
        (await this.Books(book => new { book.Id, Shelf = shelf, Fixed = 1, Empty = string.Empty }))
            .Should().Equal(new { Id = 7, Shelf = "fiction", Fixed = 1, Empty = "" });
    }

    [TestMethod]
    public async Task GetAsync_ShouldConvertTheValue_GivenANumericConversion()
    {
        this.RespondWith(200, BookWithAuthor);
        (await this.Books(book => (long?) book.Pages)).Should().Equal(412L);
    }

    [TestMethod]
    public async Task GetAsync_ShouldKeepTheValue_GivenAConversionToABaseType()
    {
        this.RespondWith(200, BookWithAuthor);
        (await this.Books(book => (object) book.Pages)).Should().Equal(412);
    }

    [TestMethod]
    public async Task GetAsync_ShouldConvertTheValue_GivenAConversionBetweenNullableTypes()
    {
        this.RespondWith(200, BookWithAuthor);
        (await this.Books(book => (long?) book.Rating)).Should().Equal(4L);
    }

    [TestMethod]
    public async Task GetAsync_ShouldKeepNull_GivenAConversionOfNull()
    {
        this.RespondWith(200, BookWithoutAuthor);
        (await this.Books(book => (long?) book.Rating)).Should().Equal(new long?[] { null });
    }

    [TestMethod]
    public async Task GetAsync_ShouldReadTheRelatedRow_GivenAToOneRelation()
    {
        this.RespondWith(200, BookWithAuthor);
        (await this.Books(book => book.Author!.Name)).Should().Equal("Frank Herbert");
    }

    [TestMethod]
    public async Task GetAsync_ShouldReadNull_GivenAMissingRelatedRow()
    {
        this.RespondWith(200, BookWithoutAuthor);
        (await this.Books(book => book.Author!.Name)).Should().Equal(new string?[] { null });
    }

    [TestMethod]
    public async Task GetAsync_ShouldReadTheDefault_GivenAValueOfAMissingRelatedRow()
    {
        this.RespondWith(200, BookWithoutAuthor);
        (await this.Books(book => new { AuthorId = book.Author!.Id })).Should().Equal(new { AuthorId = 0 });
    }

    [TestMethod]
    public async Task GetAsync_ShouldReadTheDefault_GivenAValueSelectedOnItsOwnFromAMissingRelatedRow()
    {
        this.RespondWith(200, BookWithoutAuthor);
        (await this.Books(book => book.Author!.Id)).Should().Equal(0);
    }

    [TestMethod]
    public async Task GetAsync_ShouldReadEveryRelatedRow_GivenAToManyRelation()
    {
        this.RespondWith(200, BookWithAuthor);
        (await this.Books(book => book.Reviews.Count)).Should().Equal(2);
    }

    [TestMethod]
    public async Task GetAsync_ShouldBuildAValuePerRelatedRow_GivenASelectionOverAToManyRelation()
    {
        this.RespondWith(200, BookWithAuthor);
        (await this.Books(book => book.Reviews.Select(review => new { review.Id }))).Should().ContainSingle()
            .Which.Should().Equal(new { Id = 1 }, new { Id = 2 });
    }

    [TestMethod]
    public async Task GetAsync_ShouldReadNoValue_GivenASelectionOverAToManyRelationWithoutRows()
    {
        this.RespondWith(200, BookWithoutAuthor);
        (await this.Books(book => book.Reviews.Select(review => review.Id))).Should().ContainSingle()
            .Which.Should().BeEmpty();
    }

    [TestMethod]
    public async Task GetAsync_ShouldReadNull_GivenASelectionOverAMissingToManyRelation()
    {
        this.RespondWith(200, BookWithoutReviews);
        (await this.Books(book => book.Reviews.Select(review => review.Id))).Should().ContainSingle().Which.Should().BeNull();
    }

    [TestMethod]
    public async Task GetAsync_ShouldReturnTheRow_GivenTheRowItself()
    {
        this.RespondWith(200, BookWithAuthor);
        (await this.Books(book => book)).Should().ContainSingle().Which.Title.Should().Be("Dune");
    }

    [TestMethod]
    public void GetAsync_ShouldComplete_GivenACallerThatBlocksOnItsContext()
    {
        this.RespondWith(200, BookWithAuthor);
        BlockingCaller.Completes(() => this.Books(book => book.Title))
            .Should().BeTrue("a library call must not capture the caller's synchronization context");
    }

    [TestMethod]
    public async Task GetAsync_ShouldThrowThePostgrestFailure_GivenAFailure()
    {
        this.RespondWith(400, UnknownColumnBody);
        (await this.client.Table<Book>().Invoking(table => table.GetAsync(book => book.Title))
            .Should().ThrowAsync<PostgrestException>()).Which.StatusCode.Should().Be(400);
    }
}
