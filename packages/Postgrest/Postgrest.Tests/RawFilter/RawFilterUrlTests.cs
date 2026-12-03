using System;
using System.Collections.Specialized;
using System.Web;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Interfaces;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.RawFilter;

/// <summary>
///     How a raw <c>Filter(column, op, criterion)</c> becomes a query parameter of the request URL.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class RawFilterUrlTests
{
    private readonly Client client = new("http://localhost:54321/rest/v1");

    private static NameValueCollection Query(IPostgrestTable<User> table) =>
        HttpUtility.ParseQueryString(new Uri(table.GenerateUrl()).Query);

    [TestMethod]
    public void Filter_ShouldSendTheOperatorAndCriterionVerbatim() =>
        Query(this.client.Table<User>().Filter("username", "like", "%bot"))["username"].Should()
            .Be("like.%bot", "a raw filter is sent as given, without the * wildcard translation of Operator.Like");

    [TestMethod]
    public void Filter_ShouldKeepANegatedOperator() =>
        Query(this.client.Table<User>().Filter("username", "not.in", "(\"supabot\",\"kiwicopple\")"))["username"]
            .Should().Be("not.in.(\"supabot\",\"kiwicopple\")");

    [TestMethod]
    public void Filter_ShouldSendEachRawFilter_GivenTwoOnTheSameColumn() =>
        Query(this.client.Table<User>().Filter("username", "gte", "a").Filter("username", "lt", "m"))
            .GetValues("username").Should().Equal("gte.a", "lt.m");

    [TestMethod]
    public void Filter_ShouldSendTheRawFilterNextToTheTypedOnes() =>
        Query(this.client.Table<User>().Filter("status", Operator.Equals, "ONLINE").Filter("username", "match", "^s"))
            .AllKeys.Should().Contain(new[] { "status", "username" });

    [TestMethod]
    public void Clear_ShouldDropThePendingRawFilters()
    {
        var table = this.client.Table<User>().Filter("username", "eq", "supabot");
        table.Clear();
        Query(table)["username"].Should().BeNull();
    }
}
