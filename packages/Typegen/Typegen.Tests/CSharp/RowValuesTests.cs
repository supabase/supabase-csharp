using FluentAssertions;
using Typegen.Tests.Support;

namespace Typegen.Tests.CSharp;

/// <summary>
///     The insert and update records: the columns they take, which are required, and the values they hand to
///     <c>InsertAsync</c> and <c>UpdateAsync</c>.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class RowValuesTests
{
    private static readonly MetadataBuilder Books = new MetadataBuilder().Table("books",
        new ColumnSpec("id", "int8", Identity: true, IdentityGeneration: "ALWAYS", PrimaryKey: true),
        new ColumnSpec("title", "text"),
        new ColumnSpec("subtitle", "text", Nullable: true),
        new ColumnSpec("tags", "_text", Default: "'{}'::text[]"),
        new ColumnSpec("length", "int4", Generated: true, Nullable: true),
        new ColumnSpec("locked", "bool", Nullable: true, Updatable: false));

    private static async Task<string> CodeOf(MetadataBuilder metadata) => (await Generation.OfAsync(metadata)).Code;

    [TestMethod]
    public async Task WriteInsert_ShouldTakeTheRequiredColumnsAndInitTheOthers() =>
        (await CodeOf(Books)).Should().Contain("""
                public sealed record BooksInsert(string Title) : global::Supabase.Postgrest.WriteRowValues.IPostgrestInsert<Books>
                {
                    private string? subtitleValue;
                    private bool subtitleIsSet;

                    public string? Subtitle
                    {
                        get => this.subtitleValue;
                        init
                        {
                            this.subtitleValue = value;
                            this.subtitleIsSet = true;
                        }
                    }

                    private global::System.Collections.Generic.IReadOnlyList<string> tagsValue = default!;
                    private bool tagsIsSet;

                    public global::System.Collections.Generic.IReadOnlyList<string> Tags
                    {
                        get => this.tagsValue;
                        init
                        {
                            this.tagsValue = value;
                            this.tagsIsSet = true;
                        }
                    }

                    global::System.Collections.Generic.IReadOnlyDictionary<string, object?> global::Supabase.Postgrest.WriteRowValues.IPostgrestInsert<Books>.Values
                    {
                        get
                        {
                            var values = new global::System.Collections.Generic.Dictionary<string, object?>
                            {
                                ["title"] = this.Title,
                            };
                            if (this.subtitleIsSet)
                                values["subtitle"] = this.subtitleValue;
                            if (this.tagsIsSet)
                                values["tags"] = this.tagsValue;
                            return values;
                        }
                    }
                }

            """.Replace("\r\n", "\n"));

    [TestMethod]
    public async Task WriteUpdate_ShouldInitEveryWritableColumn() =>
        (await CodeOf(Books)).Should().Contain("""
                public sealed record BooksUpdate : global::Supabase.Postgrest.WriteRowValues.IPostgrestUpdate<Books>
                {
                    private string titleValue = default!;
                    private bool titleIsSet;

            """.Replace("\r\n", "\n")).And.Contain("""
                            var values = new global::System.Collections.Generic.Dictionary<string, object?>();
                            if (this.titleIsSet)
                                values["title"] = this.titleValue;
                            if (this.subtitleIsSet)
                                values["subtitle"] = this.subtitleValue;
                            if (this.tagsIsSet)
                                values["tags"] = this.tagsValue;
                            return values;

            """.Replace("\r\n", "\n"));

    [TestMethod]
    public async Task WriteInsert_ShouldTakeNoColumnAsRequired_GivenAView() =>
        (await CodeOf(new MetadataBuilder().View("titles", true, true, true, new ColumnSpec("title", "text"))))
        .Should().Contain("public sealed record TitlesInsert : global::Supabase.Postgrest.WriteRowValues.IPostgrestInsert<Titles>\n");

    [TestMethod]
    public async Task WriteInsert_ShouldTakeANullableColumnAsOptional_GivenNoDefault() =>
        (await CodeOf(new MetadataBuilder().Table("notes", new ColumnSpec("body", "text", Nullable: true))))
        .Should().Contain("public sealed record NotesInsert : global::Supabase.Postgrest.WriteRowValues.IPostgrestInsert<Notes>\n");

    [TestMethod]
    public async Task WriteInsert_ShouldTakeAnIdentityColumnAsOptional_GivenAnIdentityByDefault() =>
        (await CodeOf(new MetadataBuilder().Table("notes", new ColumnSpec("id", "int8", Identity: true, IdentityGeneration: "BY DEFAULT"))))
        .Should().Contain("public sealed record NotesInsert : global::Supabase.Postgrest.WriteRowValues.IPostgrestInsert<Notes>\n")
        .And.Contain("values[\"id\"] = this.idValue;");

    [TestMethod]
    public async Task WriteInsert_ShouldNumberTheProperty_GivenAColumnNamedLikeTheFieldOfAnother() =>
        (await CodeOf(new MetadataBuilder().Table("notes", new ColumnSpec("2", "text", Nullable: true), new ColumnSpec("2_value", "text", Nullable: true))))
        .Should().Contain("public string? _2Value2\n");

    [TestMethod]
    [DataRow("date", "global::System.DateTime")]
    [DataRow("time", "global::System.TimeSpan")]
    [DataRow("timestamp", "global::System.DateTime")]
    [DataRow("timestamptz", "global::System.DateTimeOffset")]
    public async Task WriteInsert_ShouldTakeTheServerTimeOrATime_GivenADateOrTimeColumn(string format, string type) =>
        (await CodeOf(new MetadataBuilder().Table("events", new ColumnSpec("at", format)))).Should()
            .Contain($"public sealed record EventsInsert(global::Supabase.Postgrest.WriteServerTime.ServerTimeOr<{type}> At) :")
            .And.Contain($"public {type} At {{ get; init; }}\n", "the row type is unchanged");

    [TestMethod]
    public async Task WriteUpdate_ShouldTakeTheServerTimeOrATimeOrNull_GivenANullableDateColumn() =>
        (await CodeOf(new MetadataBuilder().Table("events", new ColumnSpec("at", "timestamptz", Nullable: true)))).Should()
            .Contain("public global::Supabase.Postgrest.WriteServerTime.ServerTimeOr<global::System.DateTimeOffset>? At\n")
            .And.Contain("private global::Supabase.Postgrest.WriteServerTime.ServerTimeOr<global::System.DateTimeOffset>? atValue;\n");

    [TestMethod]
    [DataRow("_date", "pg_catalog", "global::System.Collections.Generic.IReadOnlyList<global::System.DateTime>")]
    [DataRow("timetz", "pg_catalog", "string")]
    [DataRow("date", "public", "global::System.Text.Json.JsonElement")]
    public async Task WriteInsert_ShouldTakeTheColumnType_GivenAColumnThatIsNotADateOrTime(string format, string schema, string type) =>
        (await CodeOf(new MetadataBuilder().Table("events", new ColumnSpec("at", format, TypeSchema: schema))))
        .Should().Contain($"public sealed record EventsInsert({type} At) :");
}
