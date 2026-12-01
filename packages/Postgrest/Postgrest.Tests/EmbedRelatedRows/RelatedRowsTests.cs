using System;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Common;

namespace Postgrest.Tests.EmbedRelatedRows;

/// <summary>
///     How a <see cref="RelatedRows" /> renders into PostgREST's resource embedding syntax and which misuse it
///     refuses before any request: <c>[...][alias:]relationship[!hint][!join](columns[,nested])</c>.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class RelatedRowsTests
{
    [TestMethod]
    public void Render_ShouldSelectEveryColumn_GivenNoColumns() =>
        RelatedRows.Of("messages").Render().Should().Be("messages(*)");

    [TestMethod]
    public void Render_ShouldListTheColumns_GivenColumns() =>
        RelatedRows.Of("messages").Select("id", "message").Render().Should().Be("messages(id,message)");

    [TestMethod]
    public void Render_ShouldPrefixTheAlias_GivenAnAlias() =>
        RelatedRows.Of("messages").As("posts").Render().Should().Be("posts:messages(*)");

    [TestMethod]
    public void Render_ShouldSuffixTheHint_GivenAHint() =>
        RelatedRows.Of("movie").Through("foreign_key_test_relation_1").Render()
            .Should().Be("movie!foreign_key_test_relation_1(*)");

    [TestMethod]
    public void Render_ShouldSuffixAnInnerJoin_GivenInner() =>
        RelatedRows.Of("messages").Joined(ReferenceAttribute.JoinType.Inner).Render().Should().Be("messages!inner(*)");

    [TestMethod]
    public void Render_ShouldSuffixALeftJoin_GivenLeft() =>
        RelatedRows.Of("messages").Joined(ReferenceAttribute.JoinType.Left).Render().Should().Be("messages!left(*)");

    [TestMethod]
    public void Render_ShouldPutTheHintBeforeTheJoin_GivenBoth() =>
        RelatedRows.Of("movie").Through("fk").Joined(ReferenceAttribute.JoinType.Inner).Render()
            .Should().Be("movie!fk!inner(*)");

    [TestMethod]
    public void Render_ShouldPrefixThreeDots_GivenSpread() =>
        RelatedRows.Of("users").Select("username").Spread().Render().Should().Be("...users(username)");

    [TestMethod]
    public void Render_ShouldNestTheEmbeds_GivenEmbedding() =>
        RelatedRows.Of("messages").Select("id")
            .Embedding(RelatedRows.Of("users").Select("username"))
            .Embedding(RelatedRows.Of("channels").Select("slug"))
            .Render().Should().Be("messages(id,users(username),channels(slug))");

    [TestMethod]
    public void Render_ShouldNestToAnyDepth()
    {
        var deepest = RelatedRows.Of("c");
        var middle = RelatedRows.Of("b").Embedding(deepest);
        RelatedRows.Of("a").Embedding(middle).Render().Should().Be("a(*,b(*,c(*)))");
    }

    [TestMethod]
    public void Of_ShouldNotChangeTheOriginal_GivenAChainedCall()
    {
        var original = RelatedRows.Of("messages");
        original.As("posts");
        original.Render().Should().Be("messages(*)", "a RelatedRows is immutable");
    }

    [TestMethod]
    public void Of_ShouldThrow_GivenAnEmptyRelationship()
    {
        var act = () => RelatedRows.Of("");
        act.Should().Throw<ArgumentException>().WithMessage("The relationship*");
    }

    [TestMethod]
    public void Of_ShouldThrow_GivenANullRelationship()
    {
        var act = () => RelatedRows.Of(null!);
        act.Should().Throw<ArgumentException>().WithMessage("The relationship*");
    }

    [TestMethod]
    public void As_ShouldThrow_GivenAnEmptyAlias()
    {
        var act = () => RelatedRows.Of("messages").As(" ");
        act.Should().Throw<ArgumentException>().WithMessage("The alias*");
    }

    [TestMethod]
    public void Through_ShouldThrow_GivenAnEmptyHint()
    {
        var act = () => RelatedRows.Of("messages").Through("");
        act.Should().Throw<ArgumentException>().WithMessage("The hint*");
    }

    [TestMethod]
    public void Select_ShouldThrow_GivenNoColumn()
    {
        var act = () => RelatedRows.Of("messages").Select();
        act.Should().Throw<ArgumentException>().WithMessage("At least one column*");
    }

    [TestMethod]
    public void Select_ShouldThrow_GivenANullArray()
    {
        var act = () => RelatedRows.Of("messages").Select(null!);
        act.Should().Throw<ArgumentException>().WithMessage("At least one column*");
    }

    [TestMethod]
    public void Embedding_ShouldThrow_GivenNull()
    {
        var act = () => RelatedRows.Of("messages").Embedding(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [TestMethod]
    public void Embed_ShouldThrow_GivenNullRelatedRowsOnATable()
    {
        var act = () => new Client("http://localhost:54321/rest/v1").Table<Channel>().Embed(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [TestMethod]
    public void Embed_ShouldThrow_GivenNullRelatedRowsOnAFunctionCall()
    {
        var act = () => new Client("http://localhost:54321/rest/v1").CallFunction<Channel>("f").Embed(null!);
        act.Should().Throw<ArgumentNullException>();
    }
}
