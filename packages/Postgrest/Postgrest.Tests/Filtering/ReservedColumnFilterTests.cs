using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Web;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Interfaces;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.Filtering;

/// <summary>
///     The query key of a filter on a column named like an option of the request, such as <c>limit</c>. PostgREST
///     reads the bare key as the option and drops the filter without an error, so the column is double-quoted:
///     https://github.com/supabase/sdk/blob/main/packages/capability-matrix/specs/database/using_filters/eq.md
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class ReservedColumnFilterTests
{
    private readonly Client client = new("http://localhost:54321/rest/v1");

    private static NameValueCollection Query(IPostgrestTable<Quota> table) =>
        HttpUtility.ParseQueryString(new Uri(table.GenerateUrl()).Query);

    [TestMethod]
    [DataRow("select")]
    [DataRow("columns")]
    [DataRow("on_conflict")]
    [DataRow("order")]
    [DataRow("limit")]
    [DataRow("offset")]
    [DataRow("and")]
    [DataRow("or")]
    public void Filter_ShouldQuoteTheColumn_GivenTheNameOfARequestOption(string column) =>
        Query(this.client.Table<Quota>().Filter(column, Operator.Equals, 100)).AllKeys.Should().Equal($"\"{column}\"");

    [TestMethod]
    [DataRow("plans.order", "plans.\"order\"")]
    [DataRow("plans.limit", "plans.\"limit\"")]
    [DataRow("plans.offset", "plans.\"offset\"")]
    [DataRow("plans.and", "plans.\"and\"")]
    [DataRow("accounts.plans.or", "accounts.plans.\"or\"")]
    public void Filter_ShouldQuoteTheLastSegment_GivenAReservedColumnOfAnEmbeddedTable(string column, string key) =>
        Query(this.client.Table<Quota>().Filter(column, Operator.Equals, 1)).AllKeys.Should().Equal(key);

    [TestMethod]
    [DataRow("limits")]
    [DataRow("Limit")]
    [DataRow("plans.select")]
    [DataRow("plans.columns")]
    [DataRow("plans.on_conflict")]
    [DataRow("limit.id")]
    [DataRow("settings->>limit")]
    [DataRow("\"limit\"")]
    [DataRow("plans.\"order\"")]
    public void Filter_ShouldSendTheColumnAsGiven_GivenAKeyPostgrestReadsAsAFilter(string column) =>
        Query(this.client.Table<Quota>().Filter(column, Operator.Equals, 1)).AllKeys.Should().Equal(column);

    [TestMethod]
    public void Filter_ShouldKeepTheFilter_GivenTheOptionOfTheSameName()
    {
        var query = Query(this.client.Table<Quota>().Filter("limit", Operator.Equals, 100).Limit(5));
        (query["\"limit\""], query["limit"]).Should().Be(("eq.100", "5"));
    }

    [TestMethod]
    public void Filter_ShouldQuoteTheColumn_GivenARawFilter() =>
        Query(this.client.Table<Quota>().Filter("order", "gte", "2"))["\"order\""].Should().Be("gte.2");

    [TestMethod]
    public void Filter_ShouldQuoteTheColumn_GivenAList() =>
        Query(this.client.Table<Quota>().Filter("limit", Operator.In, new List<object> { 1, 2 }))["\"limit\""]
            .Should().Be("in.(\"1\",\"2\")");

    [TestMethod]
    public void Not_ShouldQuoteTheColumn() =>
        Query(this.client.Table<Quota>().Not("limit", Operator.Equals, 100))["\"limit\""].Should().Be("not.eq.100");

    [TestMethod]
    public void Match_ShouldQuoteTheColumn() =>
        Query(this.client.Table<Quota>().Match(new Dictionary<string, string> { { "limit", "100" } }))["\"limit\""]
            .Should().Be("eq.100");

    [TestMethod]
    public void Where_ShouldQuoteTheColumn_GivenAModelProperty() =>
        Query(this.client.Table<Quota>().Where(quota => quota.Limit == 100))["\"limit\""].Should().Be("eq.100");

    [TestMethod]
    public void Or_ShouldSendTheGroupAndItsColumnsBare() =>
        Query(this.client.Table<Quota>().Or(LimitOrOrder()))["or"].Should().Be("(limit.eq.100,order.eq.2)");

    [TestMethod]
    public void Not_ShouldSendTheGroupAndItsColumnsBare_GivenALogicalGroup() =>
        Query(this.client.Table<Quota>().Not(new QueryFilter(Operator.Or, LimitOrOrder())))["not.or"].Should()
            .Be("(limit.eq.100,order.eq.2)");

    private static List<IPostgrestQueryFilter> LimitOrOrder() => new()
    {
        new QueryFilter("limit", Operator.Equals, 100),
        new QueryFilter("order", Operator.Equals, 2)
    };
}
