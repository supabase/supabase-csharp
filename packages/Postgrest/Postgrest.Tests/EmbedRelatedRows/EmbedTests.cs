using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Common;
using Supabase.Postgrest.Exceptions;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.EmbedRelatedRows;

/// <summary>
///     Embedding related rows against a live PostgREST on the seeded tables. Other E2E classes add rows to the
///     shared tables, so each test asserts the shape and the relation between the parent and the nested rows
///     rather than fixed rows.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class EmbedTests
{
    private static List<JsonElement> Rows(string? content) =>
        JsonDocument.Parse(content!).RootElement.EnumerateArray().ToList();

    private static async Task<List<JsonElement>> Users(RelatedRows embed, params (string Column, Operator Op, string Value)[] filters)
    {
        var table = LocalStack.Client().Table<User>().Select("username").Embed(embed);
        table = filters.Aggregate(table, (current, filter) => current.Filter(filter.Column, filter.Op, filter.Value));
        return Rows((await table.Get()).Content);
    }

    private static bool Has(JsonElement element, string property) => element.TryGetProperty(property, out _);

    private static async Task<int> UserCount() => (await LocalStack.Client().Table<User>().Get()).Models.Count;

    [TestMethod]
    public async Task Embed_ShouldNestAnArrayUnderTheRelationship_GivenAToManyRelationship() =>
        (await Users(RelatedRows.Of("messages").Select("id")))
        .Should().OnlyContain(row => row.GetProperty("messages").ValueKind == JsonValueKind.Array);

    [TestMethod]
    public async Task Embed_ShouldNestAnObjectUnderTheRelationship_GivenAToOneRelationship()
    {
        var messages = Rows((await LocalStack.Client().Table<Message>().Select("id,username")
            .Embed(RelatedRows.Of("users").Select("username")).Get()).Content);
        messages.Should().NotBeEmpty().And.OnlyContain(row =>
            row.GetProperty("users").GetProperty("username").GetString() == row.GetProperty("username").GetString());
    }

    [TestMethod]
    public async Task Embed_ShouldSelectEveryColumnOfTheRelatedRows_GivenNoColumns()
    {
        var messages = Rows((await LocalStack.Client().Table<Message>().Select("id")
            .Embed(RelatedRows.Of("users")).Get()).Content);
        messages.Should().NotBeEmpty().And.OnlyContain(row =>
            Has(row.GetProperty("users"), "inserted_at") && Has(row.GetProperty("users"), "status"));
    }

    [TestMethod]
    public async Task Embed_ShouldKeepEveryParentRow_GivenDefaultAndLeftJoins()
    {
        var expected = await UserCount();
        (await Users(RelatedRows.Of("messages"))).Should().HaveCount(expected);
        (await Users(RelatedRows.Of("messages").Joined(ReferenceAttribute.JoinType.Left))).Should().HaveCount(expected);
    }

    [TestMethod]
    public async Task Embed_ShouldDropParentsWithoutAMatch_GivenAnInnerJoin()
    {
        var withMessages = (await LocalStack.Client().Table<Message>().Select("username").Get()).Models
            .Select(message => message.UserName).Distinct().Count();
        var rows = await Users(RelatedRows.Of("messages").Joined(ReferenceAttribute.JoinType.Inner));
        rows.Should().HaveCount(withMessages).And.OnlyContain(row => row.GetProperty("messages").GetArrayLength() > 0);
    }

    [TestMethod]
    public async Task Embed_ShouldRenameTheNestedProperty_GivenAnAlias()
    {
        var rows = await Users(RelatedRows.Of("messages").As("posts"));
        rows.Should().NotBeEmpty().And.OnlyContain(row =>
            Has(row, "posts") && !Has(row, "messages"));
    }

    [TestMethod]
    public async Task Embed_ShouldEmbedTheSameRelationshipTwice_GivenDifferentAliases()
    {
        var rows = await Users(RelatedRows.Of("messages").As("firstPosts").Select("id"),
            ("username", Operator.Equals, "supabot"));
        var both = Rows((await LocalStack.Client().Table<User>().Select("username")
            .Embed(RelatedRows.Of("messages").As("posts").Select("id"))
            .Embed(RelatedRows.Of("messages").As("again").Select("message"))
            .Filter("username", Operator.Equals, "supabot").Get()).Content).Single();
        (rows.Count, Has(both, "posts"), Has(both, "again")).Should().Be((1, true, true));
    }

    [TestMethod]
    public async Task Embed_ShouldResolveAnAmbiguousRelationship_GivenAHint()
    {
        var rows = Rows((await LocalStack.Client().Table<ForeignKeyTestModel>().Select("id")
            .Embed(RelatedRows.Of("movie").Through("foreign_key_test_relation_1").Select("name")).Get()).Content);
        rows.Should().NotBeEmpty().And.OnlyContain(row => Has(row.GetProperty("movie"), "name"));
    }

    [TestMethod]
    public async Task Embed_ShouldFail_GivenAnAmbiguousRelationshipWithoutAHint()
    {
        var act = () => LocalStack.Client().Table<ForeignKeyTestModel>().Select("id")
            .Embed(RelatedRows.Of("movie")).Get();
        (await act.Should().ThrowAsync<PostgrestException>()).Which.Content.Should().Contain("PGRST201");
    }

    [TestMethod]
    public async Task Embed_ShouldNestRelatedRowsOfRelatedRows_GivenEmbedding()
    {
        var channels = Rows((await LocalStack.Client().Table<Channel>().Select("slug")
            .Embed(RelatedRows.Of("messages").Select("id")
                .Embedding(RelatedRows.Of("users").Select("username"))).Get()).Content);
        channels.SelectMany(channel => channel.GetProperty("messages").EnumerateArray()).Should().NotBeEmpty()
            .And.OnlyContain(message => Has(message.GetProperty("users"), "username"));
    }

    [TestMethod]
    public async Task Embed_ShouldNestThroughAThirdLevel_GivenTwoNestedEmbeds()
    {
        var users = await Users(RelatedRows.Of("messages").Select("id")
            .Embedding(RelatedRows.Of("channels").Select("slug")));
        users.SelectMany(user => user.GetProperty("messages").EnumerateArray()).Should().NotBeEmpty()
            .And.OnlyContain(message => Has(message.GetProperty("channels"), "slug"));
    }

    [TestMethod]
    public async Task Embed_ShouldFlattenTheRelatedColumns_GivenSpread()
    {
        var messages = Rows((await LocalStack.Client().Table<Message>().Select("id")
            .Embed(RelatedRows.Of("users").Select("username").Spread()).Get()).Content);
        messages.Should().NotBeEmpty().And.OnlyContain(row =>
            Has(row, "username") && !Has(row, "users"));
    }

    [TestMethod]
    public async Task Embed_ShouldKeepTheParentRowsAndFilterTheNestedOnes_GivenAScopedFilter()
    {
        var rows = await Users(RelatedRows.Of("messages").Select("message"), ("messages.message", Operator.Equals, "no-such-message"));
        (rows.Count, rows.All(row => row.GetProperty("messages").GetArrayLength() == 0)).Should().Be((await UserCount(), true));
    }

    [TestMethod]
    public async Task Embed_ShouldDropTheParentRows_GivenAScopedFilterAndAnInnerJoin() =>
        (await Users(RelatedRows.Of("messages").Select("message").Joined(ReferenceAttribute.JoinType.Inner),
            ("messages.message", Operator.Equals, "no-such-message"))).Should().BeEmpty();

    [TestMethod]
    public async Task Embed_ShouldNestRowsOfAFunctionCall_GivenAChainedCall()
    {
        var rows = Rows((await LocalStack.Client().CallFunction<User>("list_users_by_status", new { wanted_status = "ONLINE" })
            .Select("username").Embed(RelatedRows.Of("messages").Select("id")).Get()).Content);
        rows.Should().NotBeEmpty().And.OnlyContain(row => row.GetProperty("messages").ValueKind == JsonValueKind.Array);
    }

    [TestMethod]
    public async Task Embed_ShouldThrowUndefinedRelationship_GivenARelatedTableInAnotherSchema()
    {
        var act = () => LocalStack.Client().WithSchema("personal").Table<User>().Select("username")
            .Embed(RelatedRows.Of("messages")).Get();
        (await act.Should().ThrowAsync<PostgrestException>()).Which.Reason.Should()
            .Be(FailureHint.Reason.UndefinedRelationship, "PostgREST resolves an embed within the schema of the request only");
    }
}
