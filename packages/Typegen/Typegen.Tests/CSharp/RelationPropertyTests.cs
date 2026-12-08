using FluentAssertions;
using Typegen.Tests.Support;

namespace Typegen.Tests.CSharp;

/// <summary>
///     The relation properties a foreign key gives both tables: to-one on the referencing row, to-many or to-one on
///     the referenced row, named after the other table or, when two keys join the same tables, after the key's
///     columns. The keys that get no property, with their note.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class RelationPropertyTests
{
    private const string Reference = "global::Supabase.Postgrest.Attributes.Reference";
    private const string Left = "global::Supabase.Postgrest.Attributes.ReferenceAttribute.JoinType.Left";

    private static MetadataBuilder AuthorsAndBooks() => new MetadataBuilder()
        .Table("authors", new ColumnSpec("id", "int8", PrimaryKey: true, Default: "1"))
        .Table("books", new ColumnSpec("id", "int8"), new ColumnSpec("author_id", "int8"), new ColumnSpec("editor_id", "int8", Nullable: true));

    private static async Task<string> CodeOf(MetadataBuilder metadata) => (await Generation.OfAsync(metadata)).Code;

    [TestMethod]
    public async Task Of_ShouldGiveTheReferencingRowTheReferencedRow() =>
        (await CodeOf(AuthorsAndBooks().ForeignKey("books_author_id_fkey", "books", new[] { "author_id" }, "authors"))).Should().Contain(
            $"[{Reference}(typeof(Authors), {Left}, includeInQuery: false, foreignKey: \"books_author_id_fkey\")]\n        public Authors? Authors {{ get; init; }}\n");

    [TestMethod]
    public async Task Of_ShouldGiveTheReferencedRowItsReferencingRows() =>
        (await CodeOf(AuthorsAndBooks().ForeignKey("books_author_id_fkey", "books", new[] { "author_id" }, "authors"))).Should().Contain(
            $"[{Reference}(typeof(Books), {Left}, includeInQuery: false, foreignKey: \"books_author_id_fkey\")]\n        public global::System.Collections.Generic.IReadOnlyList<Books>? Books {{ get; init; }}\n");

    [TestMethod]
    public async Task Of_ShouldGiveTheReferencedRowOneReferencingRow_GivenAOneToOneKey() =>
        (await CodeOf(AuthorsAndBooks().ForeignKey("books_author_id_fkey", "books", new[] { "author_id" }, "authors", isOneToOne: true)))
        .Should().Contain("public Books? Books { get; init; }\n");

    [TestMethod]
    public async Task Of_ShouldNameEachRelationAfterItsColumns_GivenTwoKeysJoiningTheSameTables()
    {
        var code = await CodeOf(AuthorsAndBooks()
            .ForeignKey("books_author_id_fkey", "books", new[] { "author_id" }, "authors")
            .ForeignKey("books_editor_id_fkey", "books", new[] { "editor_id" }, "authors"));
        code.Should().Contain("public Authors? AuthorsByAuthorId { get; init; }\n").And.Contain("public Authors? AuthorsByEditorId { get; init; }\n")
            .And.Contain("IReadOnlyList<Books>? BooksByAuthorId { get; init; }\n").And.Contain("IReadOnlyList<Books>? BooksByEditorId { get; init; }\n");
    }

    [TestMethod]
    public async Task Of_ShouldJoinTheColumnsInTheName_GivenACompositeKey()
    {
        var code = await CodeOf(AuthorsAndBooks()
            .ForeignKey("books_pair_fkey", "books", new[] { "author_id", "editor_id" }, "authors")
            .ForeignKey("books_author_id_fkey", "books", new[] { "author_id" }, "authors"));
        code.Should().Contain("public Authors? AuthorsByAuthorIdEditorId { get; init; }\n");
    }

    [TestMethod]
    public async Task Of_ShouldNumberTheRelation_GivenAColumnNamedLikeIt() =>
        (await CodeOf(new MetadataBuilder()
            .Table("authors", new ColumnSpec("id", "int8"))
            .Table("books", new ColumnSpec("authors", "int8"))
            .ForeignKey("books_authors_fkey", "books", new[] { "authors" }, "authors"))).Should().Contain("public Authors? Authors2 { get; init; }\n");

    [TestMethod]
    public async Task Of_ShouldNoteAndSkipTheKey_GivenAKeyToItsOwnTable()
    {
        var run = await Generation.OfAsync(new MetadataBuilder().Table("authors", new ColumnSpec("id", "int8"), new ColumnSpec("mentor_id", "int8"))
            .ForeignKey("authors_mentor_id_fkey", "authors", new[] { "mentor_id" }, "authors"));
        run.Should().Match<Generation>(generated => !generated.Code.Contains("Reference(") &&
            generated.Notes == "note: public.authors: foreign key authors_mentor_id_fkey gets no relation property: it points at its own table, which PostgREST embeds through a computed relationship only.\n");
    }

    [TestMethod]
    public async Task Of_ShouldNoteAndSkipTheKey_GivenAKeyIntoAnotherGeneratedSchema()
    {
        var run = await Generation.OfAsync(new MetadataBuilder().Schema("audit")
            .Table("authors", new ColumnSpec("id", "int8"))
            .Table("audit", "events", new ColumnSpec("author_id", "int8"))
            .ForeignKey("events_author_id_fkey", "events", new[] { "author_id" }, "authors", schema: "audit"));
        run.Should().Match<Generation>(generated => !generated.Code.Contains("Reference(") &&
            generated.Notes == "note: audit.events: foreign key events_author_id_fkey gets no relation property: it points into schema public, and PostgREST embeds within the schema of the request only.\n");
    }

    [TestMethod]
    public async Task Of_ShouldSkipTheKeySilently_GivenAKeyToARelationNotGenerated() =>
        (await Generation.OfAsync(AuthorsAndBooks().ForeignKey("books_shelf_id_fkey", "books", new[] { "author_id" }, "shelves")))
        .Should().Match<Generation>(generated => !generated.Code.Contains("Reference(") && generated.Notes.Length == 0);

    [TestMethod]
    public async Task Of_ShouldSkipTheKeySilently_GivenAKeyFromARelationNotGenerated() =>
        (await Generation.OfAsync(AuthorsAndBooks().ForeignKey("shelves_author_id_fkey", "shelves", new[] { "author_id" }, "authors")))
        .Should().Match<Generation>(generated => !generated.Code.Contains("Reference(") && generated.Notes.Length == 0);

    [TestMethod]
    public async Task Of_ShouldSkipTheKey_GivenAKeyThroughAView() =>
        (await CodeOf(AuthorsAndBooks().View("author_names", null, null, null, new ColumnSpec("id", "int8"))
            .ForeignKey("books_author_id_fkey", "books", new[] { "author_id" }, "author_names"))).Should().NotContain("Reference(");

    [TestMethod]
    public async Task Of_ShouldOrderTheRelationsByKeyName_GivenKeysListedOutOfOrder()
    {
        var code = await CodeOf(new MetadataBuilder()
            .Table("authors", new ColumnSpec("id", "int8"))
            .Table("editors", new ColumnSpec("id", "int8"))
            .Table("books", new ColumnSpec("id", "int8"))
            .ForeignKey("books_z_fkey", "books", new[] { "id" }, "authors")
            .ForeignKey("books_a_fkey", "books", new[] { "id" }, "editors"));
        code.IndexOf("Editors? Editors", StringComparison.Ordinal).Should().BeLessThan(code.IndexOf("Authors? Authors", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task Of_ShouldOrderTheRelationsByTable_GivenKeysOfSeveralTables()
    {
        var code = await CodeOf(new MetadataBuilder()
            .Table("authors", new ColumnSpec("id", "int8"))
            .Table("books", new ColumnSpec("id", "int8"))
            .Table("articles", new ColumnSpec("id", "int8"))
            .ForeignKey("books_fkey", "books", new[] { "id" }, "authors")
            .ForeignKey("articles_fkey", "articles", new[] { "id" }, "authors"));
        code.IndexOf("IReadOnlyList<Articles>", StringComparison.Ordinal).Should().BeLessThan(code.IndexOf("IReadOnlyList<Books>", StringComparison.Ordinal));
    }
}
