using System;
using System.Web;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using Supabase.Postgrest.Interfaces;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.Ranges;

/// <summary>
///     Range operators reached through the general criterion path (<c>Not</c>, <c>QueryFilter&lt;TModel, TCriterion&gt;</c>,
///     <c>Filter</c> with a non-range criterion): an <see cref="IntRange" /> is rendered, anything else is rejected
///     before the request instead of the filter being dropped.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class RangeCriterionTests
{
    private readonly Client client = new("http://localhost:54321/rest/v1");

    private static string Parameter(IPostgrestTable<User> table, string name) =>
        HttpUtility.ParseQueryString(new Uri(table.GenerateUrl()).Query)[name]!;

    [TestMethod]
    [DataRow(Operator.Adjacent)]
    [DataRow(Operator.StrictlyLeft)]
    public void Filter_ShouldReject_GivenARangeOperatorWithAString(Operator op)
    {
        var act = () => this.client.Table<User>().Filter("age_range", op, "[1,2)");
        act.Should().Throw<PostgrestException>()
            .Where(exception => exception.Reason == FailureHint.Reason.InvalidArgument)
            .WithMessage("*IntRange*");
    }

    [TestMethod]
    [DataRow(Operator.Contains, "not.cs.[1,2]")]
    [DataRow(Operator.ContainedIn, "not.cd.[1,2]")]
    [DataRow(Operator.Overlap, "not.ov.[1,2]")]
    [DataRow(Operator.StrictlyLeft, "not.sl.[1,2]")]
    [DataRow(Operator.StrictlyRight, "not.sr.[1,2]")]
    [DataRow(Operator.NotRightOf, "not.nxr.[1,2]")]
    [DataRow(Operator.NotLeftOf, "not.nxl.[1,2]")]
    [DataRow(Operator.Adjacent, "not.adj.[1,2]")]
    public void Not_ShouldNegateTheRange_GivenAnIntRange(Operator op, string expected) =>
        Parameter(this.client.Table<User>().Not("age_range", op, new IntRange(1, 2)), "age_range").Should().Be(expected);

    [TestMethod]
    public void TypedFilter_ShouldKeepTheRange_GivenARangeOperator() =>
        new QueryFilter<User, IntRange>(user => user.AgeRange!, Operator.Overlap, new IntRange(1, 2)).Criteria
            .Should().Be(new IntRange(1, 2));
}
