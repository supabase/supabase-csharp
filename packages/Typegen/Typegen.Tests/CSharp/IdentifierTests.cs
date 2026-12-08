using FluentAssertions;
using Typegen.Tests.Support;

namespace Typegen.Tests.CSharp;

/// <summary>
///     How database names become C# names: PascalCase words, the schema prefix outside <c>public</c>, and a number
///     when two names would collide or a name is taken.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class IdentifierTests
{
    private static async Task<string> CodeOfTable(string name) =>
        (await Generation.OfAsync(new MetadataBuilder().Table(name, new ColumnSpec("id", "int8")))).Code;

    [TestMethod]
    [DataRow("books", "Books")]
    [DataRow("book_reviews", "BookReviews")]
    [DataRow("BOOK_REVIEWS", "BookReviews")]
    [DataRow("bookReviews", "BookReviews")]
    [DataRow("book--reviews__", "BookReviews")]
    [DataRow("a", "A")]
    [DataRow("2fa_codes", "_2faCodes")]
    [DataRow("!!", "Value")]
    [DataRow("über", "Über")]
    public async Task Pascal_ShouldNameTheRowClass_GivenATableName(string table, string name) =>
        (await CodeOfTable(table)).Should().Contain($"public sealed class {name} : global::Supabase.Postgrest.Models.BaseModel\n");

    [TestMethod]
    public async Task Pascal_ShouldPrefixTheSchema_GivenATableOutsidePublic() =>
        (await Generation.OfAsync(new MetadataBuilder().Schema("inventory").Table("inventory", "stock_items", new ColumnSpec("id", "int8"))))
        .Code.Should().Contain("[global::Supabase.Postgrest.Attributes.Table(\"stock_items\", Schema = \"inventory\")]\n    public sealed class InventoryStockItems :");

    [TestMethod]
    public async Task Claim_ShouldNumberTheSecondName_GivenTwoTablesWithOneName()
    {
        var code = (await Generation.OfAsync(new MetadataBuilder()
            .Table("book_reviews", new ColumnSpec("id", "int8"))
            .Table("BookReviews", new ColumnSpec("id", "int8")))).Code;
        code.Should().Contain("[global::Supabase.Postgrest.Attributes.Table(\"BookReviews\", Schema = \"public\")]\n    public sealed class BookReviews :")
            .And.Contain("[global::Supabase.Postgrest.Attributes.Table(\"book_reviews\", Schema = \"public\")]\n    public sealed class BookReviews2 :");
    }

    [TestMethod]
    public async Task Claim_ShouldNumberEachFurtherName_GivenThreeTablesWithOneName()
    {
        var code = (await Generation.OfAsync(new MetadataBuilder()
            .Table("AB", new ColumnSpec("id", "int8")).Table("Ab", new ColumnSpec("id", "int8")).Table("ab", new ColumnSpec("id", "int8")))).Code;
        code.Should().Contain("Table(\"ab\", Schema = \"public\")]\n    public sealed class Ab3 :");
    }

    [TestMethod]
    [DataRow("base_url", "BaseUrl2")]
    [DataRow("table_name", "TableName2")]
    [DataRow("primary_key", "PrimaryKey2")]
    [DataRow("update", "Update2")]
    [DataRow("request_client_options", "RequestClientOptions2")]
    [DataRow("delete", "Delete2")]
    [DataRow("equals", "Equals2")]
    [DataRow("get_hash_code", "GetHashCode2")]
    [DataRow("to_string", "ToString2")]
    [DataRow("get_type", "GetType2")]
    [DataRow("memberwise_clone", "MemberwiseClone2")]
    [DataRow("reference_equals", "ReferenceEquals2")]
    [DataRow("finalize", "Finalize2")]
    [DataRow("things", "Things2")]
    public async Task Claim_ShouldNumberTheProperty_GivenAColumnNamedLikeAMemberOfTheRow(string column, string property) =>
        (await Generation.OfAsync(new MetadataBuilder().Table("things", new ColumnSpec(column, "int8")))).Code
        .Should().Contain($"[global::Supabase.Postgrest.Attributes.Column(\"{column}\")]\n        public long {property} {{ get; init; }}\n");

    [TestMethod]
    [DataRow("equality_contract", "EqualityContract2")]
    [DataRow("print_members", "PrintMembers2")]
    [DataRow("deconstruct", "Deconstruct2")]
    [DataRow("equals", "Equals2")]
    [DataRow("get_hash_code", "GetHashCode2")]
    [DataRow("to_string", "ToString2")]
    [DataRow("get_type", "GetType2")]
    [DataRow("memberwise_clone", "MemberwiseClone2")]
    [DataRow("reference_equals", "ReferenceEquals2")]
    [DataRow("finalize", "Finalize2")]
    public async Task Claim_ShouldNumberTheProperty_GivenAColumnNamedLikeAMemberOfARecord(string column, string property) =>
        (await Generation.OfAsync(new MetadataBuilder().Table("things", new ColumnSpec(column, "int8")))).Code
        .Should().Contain($"public sealed record ThingsInsert(long {property})");

    [TestMethod]
    public async Task Claim_ShouldNumberTheProperty_GivenAColumnNamedLikeTheRecord() =>
        (await Generation.OfAsync(new MetadataBuilder().Table("things", new ColumnSpec("things_insert", "int8")))).Code
        .Should().Contain("public sealed record ThingsInsert(long ThingsInsert2)");

    [TestMethod]
    public async Task Literal_ShouldEscapeTheName_GivenQuotesBackslashesAndControlCharacters() =>
        (await CodeOfTable("say \"hi\"\\\t")).Should().Contain("Table(\"say \\\"hi\\\"\\\\\\u0009\", Schema = \"public\")");
}
