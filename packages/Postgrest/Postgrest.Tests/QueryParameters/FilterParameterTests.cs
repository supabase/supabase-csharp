using System;
using System.Collections.Generic;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Supabase.Postgrest;
using Supabase.Postgrest.Common;
using Supabase.Postgrest.Interfaces;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.QueryParameters;

/// <summary>
///     The filters <c>FilterParameter</c> cannot render: they come out as an empty pair rather than a
///     malformed parameter, and a null member of a logical group is refused.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class FilterParameterTests
{
    private static IPostgrestQueryFilter Filter(Operator op, object? criteria)
    {
        var filter = Substitute.For<IPostgrestQueryFilter>();
        filter.Op.Returns(op);
        filter.Criteria.Returns(criteria);
        filter.Property.Returns("username");
        return filter;
    }

    [TestMethod]
    public void From_ShouldReturnAnEmptyPair_GivenAnOperatorWithoutAWireName() =>
        FilterParameter.From(Filter((Operator) 999, "x")).Should().Be(new KeyValuePair<string, string>());

    [TestMethod]
    public void From_ShouldReturnAnEmptyPair_GivenACriterionTheOperatorCannotRender() =>
        FilterParameter.From(Filter(Operator.Like, 5)).Should().Be(new KeyValuePair<string, string>());

    [TestMethod]
    public void From_ShouldThrow_GivenANullFilterInALogicalGroup()
    {
        var act = () => FilterParameter.From(new QueryFilter(Operator.Or, new List<IPostgrestQueryFilter> { null! }));
        act.Should().Throw<ArgumentException>().WithMessage("*non-null*");
    }

    [TestMethod]
    public void From_ShouldUseAnEmptyColumn_GivenAFilterWithoutAProperty()
    {
        var filter = Filter(Operator.Equals, "x");
        filter.Property.Returns((string?) null);
        FilterParameter.From(filter).Key.Should().BeEmpty();
    }
}
