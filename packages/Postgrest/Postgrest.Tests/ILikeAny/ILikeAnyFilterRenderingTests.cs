using System.Collections.Generic;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.ILikeAny;

/// <summary>
///     How a <see cref="Operator.ILikeAny" /> filter renders onto the PostgREST wire as <c>ilike(any).{...}</c>.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class ILikeAnyFilterRenderingTests
{
    private static string Render(IList<string> patterns) =>
        ((Table<User>) new Client("http://localhost:54321/rest/v1").Table<User>())
        .PrepareFilter(new QueryFilter("username", Operator.ILikeAny, patterns)).Value;

    [TestMethod]
    public void PrepareFilter_ShouldRenderQuotedPatternList_GivenILikeAny() =>
        Render(new List<string> { "%a%", "%o%" }).Should().Be("ilike(any).{\"*a*\",\"*o*\"}");

    [TestMethod]
    public void QueryFilter_ShouldRejectACriterionThatIsNotAList_GivenILikeAny()
    {
        var act = () => new QueryFilter("username", Operator.ILikeAny, "%a%");
        act.Should().Throw<PostgrestException>().Which.Reason.Should().Be(FailureHint.Reason.InvalidArgument,
            "ilike(any) takes a list of patterns, like the other list-valued operators");
    }
}
