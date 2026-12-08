using FluentAssertions;
using Typegen.Tests.Support;

namespace Typegen.Tests.CSharp;

/// <summary>
///     The C# type each Postgres column type is read as, with its nullability, as arrays, as enums, and the note for a
///     type with no C# counterpart.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class ColumnTypesTests
{
    private static async Task<string> CodeOf(ColumnSpec column, MetadataBuilder? metadata = null) =>
        (await Generation.OfAsync((metadata ?? new MetadataBuilder()).Table("things", column))).Code;

    [TestMethod]
    [DataRow("bool", "bool")]
    [DataRow("int2", "short")]
    [DataRow("int4", "int")]
    [DataRow("int8", "long")]
    [DataRow("float4", "float")]
    [DataRow("float8", "double")]
    [DataRow("numeric", "decimal")]
    [DataRow("uuid", "global::System.Guid")]
    [DataRow("date", "global::System.DateTime")]
    [DataRow("timestamp", "global::System.DateTime")]
    [DataRow("timestamptz", "global::System.DateTimeOffset")]
    [DataRow("time", "global::System.TimeSpan")]
    [DataRow("json", "global::System.Text.Json.JsonElement")]
    [DataRow("jsonb", "global::System.Text.Json.JsonElement")]
    public async Task Of_ShouldReadTheValueType_GivenAColumnThatIsNotNull(string format, string type) =>
        (await Generation.OfAsync(new MetadataBuilder().Table("things", new ColumnSpec("value", format)))).Should().Match<Generation>(run =>
            run.Code.Contains($"public {type} Value {{ get; init; }}\n") && run.Notes.Length == 0);

    [TestMethod]
    [DataRow("int4range", "global::Supabase.Postgrest.IntRange")]
    [DataRow("text", "string")]
    [DataRow("varchar", "string")]
    [DataRow("bpchar", "string")]
    [DataRow("char", "string")]
    [DataRow("citext", "string")]
    [DataRow("name", "string")]
    [DataRow("timetz", "string")]
    [DataRow("interval", "string")]
    [DataRow("bytea", "string")]
    [DataRow("inet", "string")]
    [DataRow("cidr", "string")]
    [DataRow("macaddr", "string")]
    [DataRow("money", "string")]
    [DataRow("xml", "string")]
    [DataRow("tsvector", "string")]
    public async Task Of_ShouldReadTheReferenceTypeInitializedForTheCompiler_GivenAColumnThatIsNotNull(string format, string type) =>
        (await CodeOf(new ColumnSpec("value", format))).Should().Contain($"public {type} Value {{ get; init; }} = default!;\n");

    [TestMethod]
    [DataRow("int8", "long?")]
    [DataRow("text", "string?")]
    public async Task Of_ShouldReadTheNullableType_GivenANullableColumn(string format, string type) =>
        (await CodeOf(new ColumnSpec("value", format, Nullable: true))).Should().Contain($"public {type} Value {{ get; init; }}\n");

    [TestMethod]
    public async Task Of_ShouldReadAReadOnlyList_GivenAnArray() =>
        (await CodeOf(new ColumnSpec("value", "_int4"))).Should()
            .Contain("public global::System.Collections.Generic.IReadOnlyList<int> Value { get; init; } = default!;\n");

    [TestMethod]
    public async Task Of_ShouldReadANullableReadOnlyList_GivenANullableArray() =>
        (await CodeOf(new ColumnSpec("value", "_text", Nullable: true))).Should()
            .Contain("public global::System.Collections.Generic.IReadOnlyList<string>? Value { get; init; }\n");

    [TestMethod]
    public async Task Of_ShouldReadTheEnum_GivenAnEnumColumn() =>
        (await CodeOf(new ColumnSpec("value", "mood", TypeSchema: "public"), new MetadataBuilder().Enum("public", "mood", "happy")))
        .Should().Contain("public Mood Value { get; init; }\n");

    [TestMethod]
    public async Task Of_ShouldReadAListOfTheEnum_GivenAnArrayOfAnEnum() =>
        (await CodeOf(new ColumnSpec("value", "_mood", TypeSchema: "public"), new MetadataBuilder().Enum("public", "mood", "happy")))
        .Should().Contain("public global::System.Collections.Generic.IReadOnlyList<Mood> Value { get; init; } = default!;\n");

    [TestMethod]
    public async Task Of_ShouldReadJsonElementAndNoteIt_GivenATypeWithoutCounterpart()
    {
        var run = await Generation.OfAsync(new MetadataBuilder().Table("things", new ColumnSpec("value", "point")));
        run.Should().Match<Generation>(generated =>
            generated.Code.Contains("public global::System.Text.Json.JsonElement Value { get; init; }\n") &&
            generated.Notes == "note: public.things.value: type pg_catalog.point is read as JsonElement.\n");
    }

    [TestMethod]
    public async Task Of_ShouldReadJsonElement_GivenABuiltinNameOutsideTheCatalog() =>
        (await CodeOf(new ColumnSpec("value", "text", TypeSchema: "public"))).Should()
            .Contain("public global::System.Text.Json.JsonElement Value { get; init; }\n", "a type named text in public is a type of its own");
}
