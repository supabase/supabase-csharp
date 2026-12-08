using FluentAssertions;
using Typegen.Tests.Support;

namespace Typegen.Tests.Schema;

/// <summary>
///     Which function overloads get a typed call, what each one returns, and the note for each overload left out:
///     one PostgREST cannot resolve, one that takes its body as an unnamed json parameter, a row or an unnamed
///     parameter, and one that returns a single row, rows the file does not declare, or an undescribed record.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class FunctionReadingTests
{
    private const string Contracts = "global::Supabase.Postgrest.CallTypedFunction";

    private static readonly ArgumentSpec[] OneNumber = { new("number", "int8") };

    private static MetadataBuilder Books() => new MetadataBuilder().Table("books", new ColumnSpec("id", "int8"));

    private static async Task<string> NotesOf(MetadataBuilder metadata) => (await Generation.OfAsync(metadata)).Notes;

    private static async Task<string> CodeOf(MetadataBuilder metadata) => (await Generation.OfAsync(metadata)).Code;

    [TestMethod]
    public async Task From_ShouldNoteThatNoFunctionIsGenerated_GivenADocumentWithoutFunctions() =>
        (await Generation.OfAsync(Books().WithoutFunctionList())).Should().Match<Generation>(run =>
            run.Notes == "note: the document lists no rpcFunctions, so no function calls are generated: update the Supabase CLI.\n" &&
            !run.Code.Contains("Functions"));

    [TestMethod]
    public async Task From_ShouldNoteTheReason_GivenAnOverloadPostgrestCannotResolve() =>
        (await Generation.OfAsync(Books().Function("pick", OneNumber, new ReturnsSpec("int8"), error: "Could not choose.")))
        .Should().Match<Generation>(run =>
            run.Notes == "note: public.pick(number pg_catalog.int8) gets no function call: Could not choose.\n" && !run.Code.Contains("Pick"));

    [TestMethod]
    [DataRow("json")]
    [DataRow("jsonb")]
    public async Task From_ShouldNoteTheBody_GivenOneUnnamedJsonParameter(string format) =>
        (await NotesOf(Books().Function("echo", new[] { new ArgumentSpec("", format) }, new ReturnsSpec(format)))).Should().Be(
            $"note: public.echo(pg_catalog.{format}) gets no function call: it takes the whole body as one unnamed json parameter, which a typed call does not send.\n");

    [TestMethod]
    public async Task From_ShouldNoteTheUnnamedParameter_GivenOneUnnamedParameterOfAnotherType() =>
        (await NotesOf(Books().Function("echo", new[] { new ArgumentSpec("", "int4") }, new ReturnsSpec("int4")))).Should().Be(
            "note: public.echo(pg_catalog.int4) gets no function call: it has an unnamed parameter, which PostgREST cannot pass by name.\n");

    [TestMethod]
    public async Task From_ShouldNoteTheUnnamedParameter_GivenAnUnnamedJsonTypeOutsideTheCatalog() =>
        (await NotesOf(Books().Function("echo", new[] { new ArgumentSpec("", "json", TypeSchema: "public") }, new ReturnsSpec("int4"))))
        .Should().Contain("it has an unnamed parameter");

    [TestMethod]
    public async Task From_ShouldNoteTheUnnamedParameter_GivenAnUnnamedJsonParameterBesideAnother() =>
        (await NotesOf(Books().Function("echo", new[] { new ArgumentSpec("", "json"), new ArgumentSpec("other", "int4") }, new ReturnsSpec("int4"))))
        .Should().Contain("it has an unnamed parameter");

    [TestMethod]
    public async Task From_ShouldGenerateTheCall_GivenOneNamedJsonParameter() =>
        (await CodeOf(Books().Function("echo", new[] { new ArgumentSpec("body", "jsonb") }, new ReturnsSpec("jsonb"))))
        .Should().Contain("public sealed record EchoFunction(global::System.Text.Json.JsonElement Body)");

    [TestMethod]
    public async Task From_ShouldNoteTheRow_GivenARowParameter() =>
        (await NotesOf(Books().Function("title_of", new[] { new ArgumentSpec("book", "books", TypeSchema: "public", Row: "books") }, new ReturnsSpec("text"))))
        .Should().Be("note: public.title_of(book public.books) gets no function call: it takes a row, which a typed call does not send.\n");

    [TestMethod]
    public async Task From_ShouldNoteTheSingleRow_GivenAFunctionThatReturnsOneRow() =>
        (await NotesOf(Books().Function("first", OneNumber, new ReturnsSpec("books", "public", Relation: "books", SetOf: "books"))))
        .Should().Be("note: public.first(number pg_catalog.int8) gets no function call: it returns a single row, which PostgREST answers with every field null when there is none.\n");

    [TestMethod]
    public async Task From_ShouldNoteTheUndeclaredRows_GivenRowsOfARelationTheDocumentKnows() =>
        (await NotesOf(Books().Function("logs", OneNumber, new ReturnsSpec("logs", "audit", Relation: "logs", SetOf: "logs"), setReturning: true)))
        .Should().Be("note: public.logs(number pg_catalog.int8) gets no function call: it returns rows of audit.logs, which this file does not declare.\n");

    [TestMethod]
    public async Task From_ShouldNoteTheUndeclaredRows_GivenRowsOfARelationOutsideTheDocument() =>
        (await NotesOf(Books().Function("users", OneNumber, new ReturnsSpec("users", "auth", SetOf: "users"), setReturning: true)))
        .Should().Be("note: public.users(number pg_catalog.int8) gets no function call: it returns rows of auth.users, which this file does not declare.\n");

    [TestMethod]
    public async Task From_ShouldNoteTheRecord_GivenARecordWithoutColumns() =>
        (await NotesOf(Books().Function("pair", OneNumber, new ReturnsSpec("record")))).Should()
            .Be("note: public.pair(number pg_catalog.int8) gets no function call: it returns a record whose columns the document does not describe.\n");

    [TestMethod]
    public async Task From_ShouldReadAValue_GivenATypeNamedRecordOutsideTheCatalog() =>
        (await CodeOf(Books().Function("pair", OneNumber, new ReturnsSpec("record", "public"))))
        .Should().Contain($"{Contracts}.IPostgrestFunction<global::System.Text.Json.JsonElement?>");

    [TestMethod]
    public async Task From_ShouldCallForRows_GivenAFunctionThatReturnsRowsOfATable() =>
        (await CodeOf(Books().Function("search", OneNumber, new ReturnsSpec("books", "public", Relation: "books", SetOf: "books"), setReturning: true)))
        .Should().Contain($"public sealed record SearchFunction(long Number) : {Contracts}.IPostgrestRowsFunction<Books>\n");

    [TestMethod]
    public async Task From_ShouldDeclareARowClass_GivenAFunctionThatReturnsATable() =>
        (await CodeOf(Books().Function("pairs", OneNumber,
            new ReturnsSpec("record", Columns: new[] { new ReturnColumnSpec("left", "int8"), new ReturnColumnSpec("right", "text", false) }), setReturning: true)))
        .Should().Contain("""
                [global::Supabase.Postgrest.Attributes.Table("pairs", Schema = "public")]
                public sealed class PairsRow : global::Supabase.Postgrest.Models.BaseModel
                {
                    [global::Supabase.Postgrest.Attributes.Column("left")]
                    public long? Left { get; init; }

                    [global::Supabase.Postgrest.Attributes.Column("right")]
                    public string Right { get; init; } = default!;
                }

                public sealed record PairsFunction(long Number) : global::Supabase.Postgrest.CallTypedFunction.IPostgrestRowsFunction<PairsRow>

            """.Replace("\r\n", "\n"));

    [TestMethod]
    [DataRow("int8", false, "long?")]
    [DataRow("text", false, "string?")]
    [DataRow("int8", true, "global::System.Collections.Generic.IReadOnlyList<long?>")]
    public async Task From_ShouldCallForTheValue_GivenAFunctionThatReturnsAValue(string format, bool setReturning, string type) =>
        (await CodeOf(Books().Function("total", OneNumber, new ReturnsSpec(format), setReturning)))
        .Should().Contain($"public sealed record TotalFunction(long Number) : {Contracts}.IPostgrestFunction<{type}>\n");

    [TestMethod]
    public async Task From_ShouldCallForNothing_GivenAFunctionThatReturnsVoid() =>
        (await CodeOf(Books().Function("touch", OneNumber, new ReturnsSpec("void"))))
        .Should().Contain($"public sealed record TouchFunction(long Number) : {Contracts}.IPostgrestFunction\n");

    [TestMethod]
    public async Task From_ShouldCallForAValue_GivenATypeNamedVoidOutsideTheCatalog() =>
        (await CodeOf(Books().Function("touch", OneNumber, new ReturnsSpec("void", "public"))))
        .Should().Contain($"{Contracts}.IPostgrestFunction<global::System.Text.Json.JsonElement?>\n");

    [TestMethod]
    public async Task From_ShouldTakeTheRequiredArgumentsFirst_GivenADefaultedArgumentListedFirst() =>
        (await CodeOf(Books().Function("count", new[] { new ArgumentSpec("after", "int8", HasDefault: true), new ArgumentSpec("before", "int8") }, new ReturnsSpec("int8"))))
        .Should().Contain("public sealed record CountFunction(long Before, long? After = null)");

    [TestMethod]
    public async Task From_ShouldOrderTheFunctionsBySchemaThenName()
    {
        var code = await CodeOf(new MetadataBuilder().Schema("archive")
            .Function("zeta", OneNumber, new ReturnsSpec("int8"))
            .Function("alpha", OneNumber, new ReturnsSpec("int8"))
            .Function("omega", OneNumber, new ReturnsSpec("int8"), schema: "archive"));
        new[] { code.IndexOf("record ArchiveOmegaFunction", StringComparison.Ordinal), code.IndexOf("record AlphaFunction", StringComparison.Ordinal), code.IndexOf("record ZetaFunction", StringComparison.Ordinal) }
            .Should().BeInAscendingOrder().And.NotContain(-1);
    }

    [TestMethod]
    public async Task From_ShouldWriteTheEnum_GivenAnEnumOfAnotherSchemaThatOnlyAFunctionTakes() =>
        (await CodeOf(new MetadataBuilder().Enum("extensions", "level", "low")
            .Function("count", new[] { new ArgumentSpec("level", "level", TypeSchema: "extensions") }, new ReturnsSpec("int8"))))
        .Should().Contain("public enum ExtensionsLevel\n");

    [TestMethod]
    public async Task From_ShouldWriteTheEnum_GivenAnEnumOfAnotherSchemaThatOnlyAFunctionReturns() =>
        (await CodeOf(new MetadataBuilder().Enum("extensions", "level", "low").Function("level_of", OneNumber, new ReturnsSpec("level", "extensions"))))
        .Should().Contain("public enum ExtensionsLevel\n");

    [TestMethod]
    public async Task From_ShouldWriteTheEnum_GivenAnEnumOfAnotherSchemaThatOnlyATableResultHolds() =>
        (await CodeOf(new MetadataBuilder().Enum("extensions", "level", "low").Function("levels", OneNumber,
            new ReturnsSpec("record", Columns: new[] { new ReturnColumnSpec("level", "level", TypeSchema: "extensions") }), setReturning: true)))
        .Should().Contain("public enum ExtensionsLevel\n");

    [TestMethod]
    public async Task From_ShouldNoteTheErrorFirst_GivenAnOverloadThatAlsoTakesARow() =>
        (await NotesOf(Books().Function("pick", new[] { new ArgumentSpec("book", "books", TypeSchema: "public", Row: "books") }, new ReturnsSpec("record"), error: "Could not choose.")))
        .Should().EndWith("gets no function call: Could not choose.\n");

    [TestMethod]
    public async Task From_ShouldNoteTheParameterFirst_GivenAnOverloadThatAlsoReturnsARecord() =>
        (await NotesOf(Books().Function("pick", new[] { new ArgumentSpec("", "int4"), new ArgumentSpec("count", "int4") }, new ReturnsSpec("record"))))
        .Should().Be("note: public.pick(pg_catalog.int4, count pg_catalog.int4) gets no function call: it has an unnamed parameter, which PostgREST cannot pass by name.\n");

    [TestMethod]
    public async Task From_ShouldNoteTheFunctionAndArgument_GivenAnArgumentOfATypeWithoutCounterpart() =>
        (await NotesOf(Books().Function("near", new[] { new ArgumentSpec("spot", "point") }, new ReturnsSpec("int8"))))
        .Should().Be("note: public.near.spot: type pg_catalog.point is read as JsonElement.\n");

    [TestMethod]
    public async Task From_ShouldNoteTheFunction_GivenAResultOfATypeWithoutCounterpart() =>
        (await NotesOf(Books().Function("spot", OneNumber, new ReturnsSpec("point"))))
        .Should().Be("note: public.spot: type pg_catalog.point is read as JsonElement.\n");
}
