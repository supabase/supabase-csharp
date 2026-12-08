using FluentAssertions;
using Typegen.Tests.Support;

namespace Typegen.Tests.CSharp;

/// <summary>
///     The C# enum of a Postgres enum: a member per label in order, the label it is written as, and the
///     <c>Unknown</c> member a label added later reads as. Which enums the file holds.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class EnumTypeTests
{
    private static async Task<string> CodeOf(MetadataBuilder metadata) => (await Generation.OfAsync(metadata)).Code;

    [TestMethod]
    public async Task Write_ShouldDeclareAMemberPerLabelThenUnknown() =>
        (await CodeOf(new MetadataBuilder().Enum("public", "genre", "sci-fi", "fantasy"))).Should().Contain("""
                [global::System.Text.Json.Serialization.JsonConverter(typeof(global::Supabase.Postgrest.Converters.PostgrestStringEnumConverter))]
                public enum Genre
                {
                    [global::System.Runtime.Serialization.EnumMember(Value = "sci-fi")]
                    SciFi,

                    [global::System.Runtime.Serialization.EnumMember(Value = "fantasy")]
                    Fantasy,

                    [global::Supabase.Postgrest.Attributes.UnknownLabel]
                    Unknown
                }

            """.Replace("\r\n", "\n"));

    [TestMethod]
    public async Task Write_ShouldNumberTheUnknownMember_GivenALabelNamedUnknown() =>
        (await CodeOf(new MetadataBuilder().Enum("public", "state", "unknown"))).Should()
            .Contain("    Unknown,\n").And.Contain("[global::Supabase.Postgrest.Attributes.UnknownLabel]\n        Unknown2\n");

    [TestMethod]
    public async Task Write_ShouldNumberTheMember_GivenTwoLabelsWithOneName() =>
        (await CodeOf(new MetadataBuilder().Enum("public", "state", "on-hold", "on_hold"))).Should().Contain("OnHold,\n").And.Contain("OnHold2,\n");

    [TestMethod]
    public async Task Write_ShouldPrefixTheSchema_GivenAnEnumOutsidePublic() =>
        (await CodeOf(new MetadataBuilder().Schema("shop").Enum("shop", "state", "open"))).Should().Contain("public enum ShopState\n");

    [TestMethod]
    public async Task Of_ShouldWriteTheEnumOfAColumn_GivenAnEnumOfASchemaNotGenerated() =>
        (await CodeOf(new MetadataBuilder().Enum("extensions", "level", "low")
            .Table("logs", new ColumnSpec("level", "level", TypeSchema: "extensions")))).Should()
            .Contain("public enum ExtensionsLevel\n").And.Contain("public ExtensionsLevel Level { get; init; }\n");

    [TestMethod]
    public async Task Of_ShouldLeaveOutAnEnum_GivenAnEnumOfASchemaNotGeneratedThatNoColumnUses() =>
        (await CodeOf(new MetadataBuilder().Enum("extensions", "level", "low"))).Should().NotContain("enum");

    [TestMethod]
    public async Task Of_ShouldLeaveOutAType_GivenATypeThatIsNotAnEnum() =>
        (await CodeOf(new MetadataBuilder().Enum("public", "point2", Array.Empty<string>()))).Should().NotContain("enum");

    [TestMethod]
    public async Task Of_ShouldOrderTheEnumsBySchemaThenName()
    {
        var code = await CodeOf(new MetadataBuilder().Schema("archive").Enum("public", "zone", "a").Enum("public", "area", "a").Enum("archive", "zone", "a"));
        new[] { code.IndexOf("enum ArchiveZone", StringComparison.Ordinal), code.IndexOf("enum Area", StringComparison.Ordinal), code.IndexOf("enum Zone", StringComparison.Ordinal) }
            .Should().BeInAscendingOrder().And.NotContain(-1);
    }

    [TestMethod]
    public async Task For_ShouldNumberTheEnum_GivenAnEnumNamedLikeATable() =>
        (await CodeOf(new MetadataBuilder().Enum("public", "books", "a").Table("books", new ColumnSpec("id", "int8"))))
        .Should().Contain("public enum Books2\n");

    [TestMethod]
    public async Task For_ShouldNumberTheRecord_GivenATableNamedLikeTheRecordOfAnother() =>
        (await CodeOf(new MetadataBuilder().Table("books", new ColumnSpec("id", "int8")).Table("books_insert", new ColumnSpec("id", "int8"))))
        .Should().Contain("public sealed record BooksInsert2(long Id) : global::Supabase.Postgrest.WriteRowValues.IPostgrestInsert<Books>");
}
