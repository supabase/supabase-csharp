using System;
using System.Web;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Postgrest;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Exceptions;
using Supabase.Postgrest.Models;

namespace Postgrest.Tests.EmbedRelatedRows;

/// <summary>
///     The <c>select</c> parameter that <c>[Reference]</c> attributes on a model add to a read: the same
///     embedding syntax that <c>RelatedRows</c> renders, with an alias and a hint when a foreign key is named,
///     the table name otherwise, and an <c>!inner</c> suffix only for inner joins.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class ReferenceSelectionTests
{
    [Table("leaf")]
    private sealed class Leaf : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }

        [Column("name")] public string? Name { get; set; }
    }

    [Table("root")]
    private sealed class Root : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }

        [Reference(typeof(Leaf), foreignKey: "fk_inner")] public Leaf Inner { get; set; } = null!;

        [Reference(typeof(Leaf), ReferenceAttribute.JoinType.Left, foreignKey: "fk_left")]
        public Leaf Left { get; set; } = null!;

        [Reference(typeof(Leaf))] public Leaf InnerLeaf { get; set; } = null!;

        [Reference(typeof(Leaf), ReferenceAttribute.JoinType.Left)]
        public Leaf LeftLeaf { get; set; } = null!;

        [Reference(typeof(Leaf), columnName: null, foreignKey: "fk_unnamed")]
        public Leaf Unnamed { get; set; } = null!;
    }

    [Table("left_branch")]
    private sealed class LeftBranch : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }

        [Reference(typeof(Leaf), ReferenceAttribute.JoinType.Left)]
        public Leaf? Leaf { get; set; }
    }

    [Table("inner_branch")]
    private sealed class InnerBranch : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }

        [Reference(typeof(Leaf))] public Leaf Leaf { get; set; } = null!;
    }

    [Table("trunk")]
    private sealed class Trunk : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }

        [Reference(typeof(LeftBranch))] public LeftBranch LeftBranch { get; set; } = null!;

        [Reference(typeof(InnerBranch), ReferenceAttribute.JoinType.Left)]
        public InnerBranch? InnerBranch { get; set; }
    }

    [Table("ping")]
    private sealed class Ping : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }

        [Reference(typeof(Pong))] public Pong Pong { get; set; } = null!;
    }

    [Table("pong")]
    private sealed class Pong : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }

        [Reference(typeof(Ping))] public Ping Ping { get; set; } = null!;
    }

    [TestMethod]
    public void GenerateUrl_ShouldStopACircularReferenceBeforeItEmbedsItselfAgain() =>
        Select<Ping>().Should().Be("*,pong!inner(id,ping!inner(id))",
            "a reference already embedded higher up is not embedded again under itself");

    [TestMethod]
    public void GenerateUrl_ShouldJoinANestedReferenceTheWayItsOwnAttributeSays()
    {
        Select<Trunk>().Should().Be(
            "*,left_branch!inner(id,leaf(id,name)),inner_branch(id,leaf!inner(id,name))",
            "a nested reference keeps its own join type, whatever the join of the reference that holds it");
    }

    [TestMethod]
    public void GetHashCode_ShouldBeEqualForReferencesThatAreEqual()
    {
        var reference = new ReferenceAttribute(typeof(Leaf), columnName: "leaf");
        var same = new ReferenceAttribute(typeof(Leaf), ReferenceAttribute.JoinType.Left, false, "leaf");

        same.Should().Be(reference);
        same.GetHashCode().Should().Be(reference.GetHashCode(), "equal references must hash alike");
    }

    [TestMethod]
    public void Equals_ShouldBeFalse_GivenSomethingOtherThanAReference() =>
        new ReferenceAttribute(typeof(Leaf), columnName: "leaf").Equals("leaf").Should().BeFalse();

    [TestMethod]
    public void Equals_ShouldBeFalse_GivenAnotherColumnOfTheSameModel() =>
        new ReferenceAttribute(typeof(Leaf), columnName: "first").Should()
            .NotBe(new ReferenceAttribute(typeof(Leaf), columnName: "second"));

    [TestMethod]
    public void Equals_ShouldBeFalse_GivenTheSameColumnOfAnotherModel() =>
        new ReferenceAttribute(typeof(Leaf), columnName: "leaf").Should()
            .NotBe(new ReferenceAttribute(typeof(Root), columnName: "leaf"));

    [TestMethod]
    public void Constructor_ShouldRejectAModelThatIsNotABaseModel()
    {
        var act = () => new ReferenceAttribute(typeof(string));
        act.Should().Throw<PostgrestException>().WithMessage("*BaseModel*").Which.Reason.Should()
            .Be(FailureHint.Reason.InvalidArgument, "only a BaseModel maps to a table that can be embedded");
    }

    [TestMethod]
    public void GenerateUrl_ShouldRenderEachReferenceAsAnEmbed()
    {
        Select<Root>().Should().Be(
            "*,Inner:fk_inner!inner(id,name),Left:fk_left(id,name),leaf!inner(id,name),leaf(id,name),:fk_unnamed!inner(id,name)",
            "a foreign key adds the alias and the hint, an inner join adds !inner, and a left join adds nothing");
    }

    private static string? Select<TModel>() where TModel : BaseModel, new() =>
        HttpUtility.ParseQueryString(new Uri(new Client("http://localhost:54321/rest/v1").Table<TModel>().GenerateUrl()).Query)["select"];
}
