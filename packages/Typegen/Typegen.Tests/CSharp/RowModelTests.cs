using FluentAssertions;
using Typegen.Tests.Support;

namespace Typegen.Tests.CSharp;

/// <summary>
///     The row class of a table, view or materialized view: its table, its primary key and columns in their order,
///     and which records are generated beside it.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class RowModelTests
{
    private static async Task<string> CodeOf(MetadataBuilder metadata) => (await Generation.OfAsync(metadata)).Code;

    [TestMethod]
    public async Task Write_ShouldDeclareTheColumnsInTheirOrder() =>
        (await CodeOf(new MetadataBuilder().Table("books", new ColumnSpec("title", "text"), new ColumnSpec("pages", "int4"))))
        .Should().Contain("""
                              [global::Supabase.Postgrest.Attributes.Table("books", Schema = "public")]
                              public sealed class Books : global::Supabase.Postgrest.Models.BaseModel
                              {
                                  [global::Supabase.Postgrest.Attributes.Column("title")]
                                  public string Title { get; init; } = default!;

                                  [global::Supabase.Postgrest.Attributes.Column("pages")]
                                  public int Pages { get; init; }
                              }

                          """.Replace("\r\n", "\n"));

    [TestMethod]
    [DataRow(null, false, null, false)]
    [DataRow("now()", false, null, false)]
    [DataRow(null, true, "BY DEFAULT", false)]
    [DataRow(null, false, null, true)]
    public async Task Write_ShouldMarkThePrimaryKeyNotInserted_GivenAKeyTheDatabaseFills(string? defaultValue, bool identity,
        string? generation, bool generated) =>
        (await CodeOf(new MetadataBuilder().Table("books",
            new ColumnSpec("id", "int8", Default: defaultValue ?? (identity || generated ? null : "nextval('books_id_seq')"),
                Identity: identity, IdentityGeneration: generation, Generated: generated, PrimaryKey: true))))
        .Should().Contain("[global::Supabase.Postgrest.Attributes.PrimaryKey(\"id\")]\n        public long Id { get; init; }\n");

    [TestMethod]
    public async Task Write_ShouldMarkThePrimaryKeyInserted_GivenAKeyTheCallerSets() =>
        (await CodeOf(new MetadataBuilder().Table("profiles", new ColumnSpec("user_id", "uuid", PrimaryKey: true))))
        .Should().Contain("[global::Supabase.Postgrest.Attributes.PrimaryKey(\"user_id\", shouldInsert: true)]\n        public global::System.Guid UserId { get; init; }\n");

    [TestMethod]
    public async Task Write_ShouldGenerateTheInsertAndUpdateRecords_GivenATable() =>
        (await CodeOf(new MetadataBuilder().Table("books", new ColumnSpec("id", "int8")))).Should()
            .Contain("public sealed record BooksInsert(long Id) :").And.Contain("public sealed record BooksUpdate :");

    [TestMethod]
    [DataRow(true, true, null, true, true)]
    [DataRow(false, true, null, false, true)]
    [DataRow(true, false, null, true, false)]
    [DataRow(null, null, true, true, true)]
    [DataRow(null, null, false, false, false)]
    [DataRow(null, null, null, false, false)]
    public async Task Write_ShouldGenerateTheRecordsTheViewAccepts_GivenAView(bool? insertEnabled, bool? updateEnabled, bool? updatable,
        bool hasInsert, bool hasUpdate)
    {
        var code = await CodeOf(new MetadataBuilder().View("titles", insertEnabled, updateEnabled, updatable, new ColumnSpec("title", "text")));
        code.Should().Contain("public sealed class Titles :");
        (code.Contains("record TitlesInsert"), code.Contains("record TitlesUpdate")).Should().Be((hasInsert, hasUpdate));
    }

    [TestMethod]
    public async Task Write_ShouldGenerateTheRowOnly_GivenAMaterializedView() =>
        (await CodeOf(new MetadataBuilder().MaterializedView("counts", new ColumnSpec("total", "int8")))).Should()
            .Contain("public sealed class Counts :").And.NotContain("record Counts");

    [TestMethod]
    public async Task Write_ShouldOrderTheRelationsBySchemaThenName()
    {
        var code = await CodeOf(new MetadataBuilder().Schema("archive")
            .Table("public", "zebras", new ColumnSpec("id", "int8"))
            .MaterializedView("apes", new ColumnSpec("id", "int8"))
            .Table("archive", "yaks", new ColumnSpec("id", "int8")));
        new[] { code.IndexOf("class ArchiveYaks ", StringComparison.Ordinal), code.IndexOf("class Apes ", StringComparison.Ordinal), code.IndexOf("class Zebras ", StringComparison.Ordinal) }
            .Should().BeInAscendingOrder().And.NotContain(-1);
    }

    [TestMethod]
    public async Task Write_ShouldOrderTheColumnsByPosition_GivenColumnsListedOutOfOrder()
    {
        var document = new MetadataBuilder().Table("books", new ColumnSpec("first", "int4"), new ColumnSpec("second", "int4")).Json()
            .Replace("\"ordinal_position\": 1", "\"ordinal_position\": 3");
        var code = (await Generation.OfAsync(document)).Code;
        code.IndexOf("Second {", StringComparison.Ordinal).Should().BeLessThan(code.IndexOf("First {", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task Write_ShouldMarkOnlyTheKeyOfItsTable_GivenTwoTablesWithAColumnOfOneName() =>
        (await CodeOf(new MetadataBuilder()
            .Table("books", new ColumnSpec("id", "int8", PrimaryKey: true, Default: "1"))
            .Table("logs", new ColumnSpec("id", "int8"))))
        .Should().Contain("[global::Supabase.Postgrest.Attributes.Column(\"id\")]\n        public long Id { get; init; }\n");
}
