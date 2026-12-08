using FluentAssertions;
using Typegen.Tests.Support;

namespace Typegen.Tests.CSharp;

/// <summary>
///     The static class per schema whose methods build function calls: one method name per function, overloads that
///     differ by their C# parameters, and a number with a note when two overloads would take the same ones.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class FunctionFactoryTests
{
    private static async Task<string> CodeOf(MetadataBuilder metadata) => (await Generation.OfAsync(metadata)).Code;

    [TestMethod]
    public async Task Write_ShouldGroupTheOverloadsOfASchema() =>
        (await CodeOf(new MetadataBuilder()
            .Function("search", new[] { new ArgumentSpec("query", "text") }, new ReturnsSpec("int8"))
            .Function("search", new[] { new ArgumentSpec("query", "text"), new ArgumentSpec("limit", "int4", HasDefault: true) }, new ReturnsSpec("int8"))
            .Function("touch", Array.Empty<ArgumentSpec>(), new ReturnsSpec("void"))
            .Function("wake", Array.Empty<ArgumentSpec>(), new ReturnsSpec("void"))))
        .Should().Contain("""
                public static class DatabaseFunctions
                {
                    public static SearchFunction Search(string query) =>
                        new(query);

                    public static SearchFunction2 Search(string query, int? limit = null) =>
                        new(query, limit);

                    public static TouchFunction Touch() =>
                        new();

                    public static WakeFunction Wake() =>
                        new();
                }

            """.Replace("\r\n", "\n"));

    [TestMethod]
    public async Task Write_ShouldNameTheClassAfterTheSchema_GivenASchemaOtherThanPublic() =>
        (await CodeOf(new MetadataBuilder().Schema("shop").Function("touch", Array.Empty<ArgumentSpec>(), new ReturnsSpec("void"), schema: "shop")))
        .Should().Contain("public static class ShopFunctions\n");

    [TestMethod]
    public async Task For_ShouldNumberTheClass_GivenATableNamedLikeIt() =>
        (await CodeOf(new MetadataBuilder().Table("database_functions", new ColumnSpec("id", "int8"))
            .Function("touch", Array.Empty<ArgumentSpec>(), new ReturnsSpec("void"))))
        .Should().Contain("public static class DatabaseFunctions2\n");

    [TestMethod]
    [DataRow("text", "text", true)]
    [DataRow("varchar", "text", false)]
    public async Task Write_ShouldNumberTheMethodAndNoteIt_GivenTwoOverloadsWithTheSameParameterTypes(string first, string second, bool secondHasDefault)
    {
        var run = await Generation.OfAsync(new MetadataBuilder()
            .Function("find", new[] { new ArgumentSpec("name", first) }, new ReturnsSpec("int8"))
            .Function("find", new[] { new ArgumentSpec("title", second, HasDefault: secondHasDefault) }, new ReturnsSpec("int8")));
        run.Should().Match<Generation>(generated => generated.Code.Contains("public static FindFunction2 Find2(") &&
            generated.Notes == "note: public.find is called with DatabaseFunctions.Find2, since another overload takes the same C# parameter types.\n");
    }

    [TestMethod]
    public async Task Write_ShouldKeepTheMethodName_GivenAValueTypeAndItsNullableForm() =>
        (await CodeOf(new MetadataBuilder()
            .Function("find", new[] { new ArgumentSpec("id", "int8") }, new ReturnsSpec("int8"))
            .Function("find", new[] { new ArgumentSpec("number", "int8", HasDefault: true) }, new ReturnsSpec("int8"))))
        .Should().Contain("public static FindFunction2 Find(long? number = null)");

    [TestMethod]
    [DataRow("to_string", "ToString2")]
    [DataRow("equals", "Equals2")]
    [DataRow("database_functions", "DatabaseFunctions2")]
    public async Task Write_ShouldNumberTheMethodWithoutNote_GivenAFunctionNamedLikeAMemberOfTheClass(string function, string method) =>
        (await Generation.OfAsync(new MetadataBuilder().Function(function, Array.Empty<ArgumentSpec>(), new ReturnsSpec("void"))))
        .Should().Match<Generation>(run => run.Code.Contains($" {method}() =>") && run.Notes.Length == 0);

    [TestMethod]
    public async Task Write_ShouldEscapeTheParameter_GivenAnArgumentNamedLikeAKeyword() =>
        (await CodeOf(new MetadataBuilder().Function("find", new[] { new ArgumentSpec("class", "text") }, new ReturnsSpec("int8"))))
        .Should().Contain("public static FindFunction Find(string @class) =>\n            new(@class);");

    [TestMethod]
    public async Task Write_ShouldNumberEachFurtherMethod_GivenThreeOverloadsWithTheSameParameterTypes() =>
        (await CodeOf(new MetadataBuilder()
            .Function("find", new[] { new ArgumentSpec("a", "text") }, new ReturnsSpec("int8"))
            .Function("find", new[] { new ArgumentSpec("b", "text") }, new ReturnsSpec("int8"))
            .Function("find", new[] { new ArgumentSpec("c", "text") }, new ReturnsSpec("int8"))))
        .Should().Contain("public static FindFunction3 Find3(string c)");

    [TestMethod]
    public async Task Write_ShouldEscapeTheParameter_GivenAnArgumentNamedLikeAnyKeyword()
    {
        var keywords = new[]
        {
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue",
            "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally",
            "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
            "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected",
            "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
            "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
            "using", "virtual", "void", "volatile", "while"
        };
        var code = await CodeOf(new MetadataBuilder().Function("find", keywords.Select(keyword => new ArgumentSpec(keyword, "text")).ToArray(), new ReturnsSpec("int8")));
        code.Should().Contain($"    new({string.Join(", ", keywords.Select(keyword => $"@{keyword}"))});");
    }
}
