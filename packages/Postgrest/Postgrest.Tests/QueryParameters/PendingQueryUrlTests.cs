using System;
using System.Collections.Generic;
using System.Web;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Interfaces;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.QueryParameters;

/// <summary>
///     How the filters and orderers pending on a table become query parameters of the request URL, for each
///     kind of criterion the generic <c>Filter</c> accepts.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class PendingQueryUrlTests
{
    private readonly Client client = new("http://localhost:54321/rest/v1");

    private static string Parameter(IPostgrestTable<User> table, string name) =>
        HttpUtility.ParseQueryString(new Uri(table.GenerateUrl()).Query)[name]!;

    [TestMethod]
    public void Filter_ShouldMatchNull_GivenEqualsAndANullCriterion() =>
        Parameter(this.client.Table<User>().Filter<string>("catchphrase", Operator.Equals, null), "catchphrase")
            .Should().Be("is.null");

    [TestMethod]
    public void Filter_ShouldNegateNull_GivenNotEqualAndANullCriterion() =>
        Parameter(this.client.Table<User>().Filter<string>("catchphrase", Operator.NotEqual, null), "catchphrase")
            .Should().Be("not.is.null");

    [TestMethod]
    public void Filter_ShouldRenderALong() =>
        Parameter(this.client.Table<User>().Filter("age", Operator.Equals, 5L), "age").Should().Be("eq.5");

    [TestMethod]
    public void Filter_ShouldRenderAFloat() =>
        Parameter(this.client.Table<User>().Filter("ratio", Operator.Equals, 1.5f), "ratio").Should().Be("eq.1.5");

    [TestMethod]
    public void Filter_ShouldRenderADictionary_GivenContains() =>
        Parameter(this.client.Table<User>().Filter("data", Operator.Contains,
            new Dictionary<string, object> { { "bar", 1 } }), "data").Should().Be("cs.{\"bar\":1}");

    [TestMethod]
    public void Filter_ShouldRenderARange_GivenOverlap() =>
        Parameter(this.client.Table<User>().Filter("age_range", Operator.Overlap, new IntRange(2, 3)), "age_range")
            .Should().Be("ov.[2,3]");

    [TestMethod]
    public void Filter_ShouldRenderTheLiteral_GivenContainsAndAString() =>
        Parameter(this.client.Table<User>().Filter("age_range", Operator.Contains, "[20,30)"), "age_range")
            .Should().Be("cs.[20,30)");

    [TestMethod]
    public void Filter_ShouldRenderTheLiteralOnTheModelColumn_GivenAnExpressionAndAString() =>
        Parameter(this.client.Table<User>().Filter(user => user.AgeRange!, Operator.ContainedIn, "[0,100)"), "age_range")
            .Should().Be("cd.[0,100)");

    [TestMethod]
    public void Not_ShouldNegateTheLiteral_GivenOverlapAndAString() =>
        Parameter(this.client.Table<User>().Not("age_range", Operator.Overlap, "[20,30)"), "age_range")
            .Should().Be("not.ov.[20,30)");

    [TestMethod]
    public void Or_ShouldQuoteTheLiteral_GivenATypedFilterWithAString() =>
        Parameter(this.client.Table<User>().Or(new List<IPostgrestQueryFilter>
        {
            new QueryFilter<User, string>(user => user.AgeRange!, Operator.Contains, "[20,30)"),
            new QueryFilter("username", Operator.Equals, "supabot")
        }), "or").Should().Be("(age_range.cs.\"[20,30)\",username.eq.supabot)");

    [TestMethod]
    public void Filter_ShouldRenderTheSearchConfig_GivenFullTextSearch() =>
        Parameter(this.client.Table<User>().Filter("catchphrase", Operator.FTS,
            new FullTextSearchConfig("fat", "english")), "catchphrase").Should().Be("fts(english).fat");

    [TestMethod]
    public void Filter_ShouldRenderTheRoundTripFormat_GivenADateTime() =>
        Parameter(this.client.Table<User>().Filter("inserted_at", Operator.Equals,
            new DateTime(2024, 1, 2, 3, 4, 5)), "inserted_at").Should().Be("eq.2024-01-02T03:04:05.0000000");

    [TestMethod]
    public void Filter_ShouldRenderTheRoundTripFormat_GivenADateTimeOffset() =>
        Parameter(this.client.Table<User>().Filter("inserted_at", Operator.Equals,
            new DateTimeOffset(2024, 1, 2, 3, 4, 5, TimeSpan.Zero)), "inserted_at")
            .Should().Be("eq.2024-01-02T03:04:05.0000000+00:00");

    [TestMethod]
    public void And_ShouldGroupTheFilters() =>
        Parameter(this.client.Table<User>().And(new List<IPostgrestQueryFilter>
        {
            new QueryFilter("a", Operator.Equals, "1"),
            new QueryFilter("b", Operator.Equals, "2")
        }), "and").Should().Be("(a.eq.1,b.eq.2)");

    [TestMethod]
    public void Or_ShouldGroupTheFilters() =>
        Parameter(this.client.Table<User>().Or(new List<IPostgrestQueryFilter>
        {
            new QueryFilter("a", Operator.Equals, "1"),
            new QueryFilter("b", Operator.Equals, "2")
        }), "or").Should().Be("(a.eq.1,b.eq.2)");

    [TestMethod]
    public void Match_ShouldFilterOnEachEntry_GivenADictionary() =>
        Parameter(this.client.Table<User>().Match(new Dictionary<string, string> { { "username", "supabot" } }),
            "username").Should().Be("eq.supabot");

    [TestMethod]
    public void Order_ShouldScopeTheColumnToTheForeignTable() =>
        Parameter(this.client.Table<User>().Order("messages", "id", Ordering.Ascending), "order")
            .Should().Be("messages(id).asc.nullsfirst");

    [TestMethod]
    public void Limit_ShouldScopeTheParameterToTheForeignTable() =>
        Parameter(this.client.Table<User>().Limit(2, "messages"), "messages.limit").Should().Be("2");

    [TestMethod]
    public void Offset_ShouldScopeTheParameterToTheForeignTable() =>
        Parameter(this.client.Table<User>().Offset(3, "messages"), "messages.offset").Should().Be("3");

    [TestMethod]
    public void Match_ShouldFilterOnThePrimaryKey_GivenAModel() =>
        Parameter(this.client.Table<User>().Match(new User { Username = "supabot" }), "username")
            .Should().Be("eq.supabot");

    [TestMethod]
    public void Order_ShouldSkipAnOrdererWithoutAWireName_GivenAnUndefinedOrdering() =>
        Parameter(this.client.Table<User>()
            .Order("username", (Ordering) 99)
            .Order("status", Ordering.Ascending), "order").Should().Be("status.asc.nullsfirst");

    [TestMethod]
    public void Order_ShouldSkipAnOrdererWithoutAWireName_GivenAnUndefinedNullPosition() =>
        Parameter(this.client.Table<User>()
            .Order("username", Ordering.Ascending, (NullPosition) 99)
            .Order("status", Ordering.Ascending), "order").Should().Be("status.asc.nullsfirst");

    [TestMethod]
    public void Clear_ShouldDropThePendingOrderers()
    {
        var table = this.client.Table<User>().Order("username", Ordering.Ascending);
        table.Clear();
        Parameter(table, "order").Should().BeNull();
    }

    [TestMethod]
    public void Filter_ShouldFilterOnTheModelColumn_GivenAnExpression() =>
        Parameter(this.client.Table<User>().Filter(user => user.Username!, Operator.Equals, "supabot"), "username")
            .Should().Be("eq.supabot");

    [TestMethod]
    public void Not_ShouldNegateOnTheModelColumn_GivenAnExpression() =>
        Parameter(this.client.Table<User>().Not(user => user.Username!, Operator.Equals, "supabot"), "username")
            .Should().Be("not.eq.supabot");

    [TestMethod]
    public void Not_ShouldNegateAListOnTheModelColumn_GivenAnExpression() =>
        Parameter(this.client.Table<User>().Not(user => user.Username!, Operator.In, new List<string> { "a", "b" }),
            "username").Should().Be("not.in.(\"a\",\"b\")");

    [TestMethod]
    public void Not_ShouldNegateADictionaryOnTheModelColumn_GivenAnExpression() =>
        Parameter(this.client.Table<User>().Not(user => user.Data!, Operator.Contains,
            new Dictionary<string, object> { { "bar", 1 } }), "data").Should().Be("not.cs.{\"bar\":1}");

    [TestMethod]
    public void OnConflict_ShouldNameTheModelColumn_GivenAnExpression() =>
        Parameter(this.client.Table<User>().OnConflict(user => user.Username!), "on_conflict").Should().Be("username");

    [TestMethod]
    public void Order_ShouldOrderOnTheModelColumn_GivenAnExpression() =>
        Parameter(this.client.Table<User>().Order(user => user.Username!, Ordering.Ascending), "order")
            .Should().Be("username.asc.nullsfirst");
}
