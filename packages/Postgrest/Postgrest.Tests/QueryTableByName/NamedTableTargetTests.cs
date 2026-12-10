using System;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;

namespace Postgrest.Tests.QueryTableByName;

/// <summary>
///     What a table opened by name targets before any request: the URL path carries the name as one escaped
///     segment, the schema resolves as it does for the model's own table, and a name that cannot be one path segment
///     is rejected.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class NamedTableTargetTests
{
    private const string BaseUrl = "http://localhost:54321/rest/v1";
    private const string Archive = "shelf_items_archive";

    [TestMethod]
    public void GenerateUrl_ShouldUseTheName() =>
        new Client(BaseUrl).From<ShelfItem>(Archive).GenerateUrl().Should().Be($"{BaseUrl}/{Archive}");

    [TestMethod]
    public void GenerateUrl_ShouldEscapeTheNameAsOneSegment_GivenANameWithReservedCharacters() =>
        new Client(BaseUrl).From<ShelfItem>("x/../rpc?f").GenerateUrl().Should().Be($"{BaseUrl}/x%2F..%2Frpc%3Ff",
            "a caller-supplied name must not reach another route or start the query string");

    [TestMethod]
    public void TableName_ShouldBeTheName() =>
        new Client(BaseUrl).From<ShelfItem>(Archive).TableName.Should().Be(Archive);

    [TestMethod]
    public void Schema_ShouldBeTheSchemaOfTheModelTable_GivenAModelWhoseTableNamesOne() =>
        new Client(BaseUrl).From<PersonalUser>("users_archive").Schema.Should().Be("personal",
            "only the name of the table changes; its [Table] schema still applies");

    [TestMethod]
    public void Schema_ShouldBeTheDerivedSchema_GivenAClientDerivedWithWithSchema() =>
        new Client(BaseUrl).WithSchema("archive").From<PersonalUser>("users_archive").Schema.Should().Be("archive",
            "a schema chosen with WithSchema wins over the schema of the table");

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow(" ")]
    [DataRow(".")]
    [DataRow("..")]
    public void From_ShouldThrowArgumentException_GivenANameThatIsNotOnePathSegment(string? name)
    {
        var act = () => new Client(BaseUrl).From<ShelfItem>(name!);
        act.Should().Throw<ArgumentException>().WithMessage("The table name must be*").Which.ParamName.Should().Be("tableName");
    }
}
