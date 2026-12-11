using System;
using System.Web;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Postgrest;
using Supabase.Postgrest.Attributes;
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

    [Table("trunk")]
    private sealed class Trunk : BaseModel
    {
        [PrimaryKey("id")] public int Id { get; set; }

        [Reference(typeof(Root))] public Root Root { get; set; } = null!;
    }

    [TestMethod]
    public void GenerateUrl_ShouldKeepTheJoinOfANestedReference()
    {
        var url = new Client("http://localhost:54321/rest/v1").Table<Trunk>().GenerateUrl();
        HttpUtility.ParseQueryString(new Uri(url).Query)["select"].Should().Be(
            "*,root!inner(id,Inner:fk_inner!inner(id,name),Left:fk_left(id,name),leaf!inner(id,name),leaf(id,name),:fk_unnamed!inner(id,name))",
            "a nested left join stays a left join under an inner join");
    }

    [TestMethod]
    public void GenerateUrl_ShouldRenderEachReferenceAsAnEmbed()
    {
        var url = new Client("http://localhost:54321/rest/v1").Table<Root>().GenerateUrl();
        HttpUtility.ParseQueryString(new Uri(url).Query)["select"].Should().Be(
            "*,Inner:fk_inner!inner(id,name),Left:fk_left(id,name),leaf!inner(id,name),leaf(id,name),:fk_unnamed!inner(id,name)",
            "a foreign key adds the alias and the hint, an inner join adds !inner, and a left join adds nothing");
    }
}
