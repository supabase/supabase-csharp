using System.Collections.Generic;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.ILikeAll;

/// <summary>
///     How a <see cref="Operator.ILikeAll" /> filter renders onto the PostgREST wire as <c>ilike(all).{...}</c>.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class ILikeAllFilterRenderingTests
{
    private static string Render(IList<string> patterns) =>
        ((Table<User>) new Client("http://localhost:54321/rest/v1").Table<User>())
        .PrepareFilter(new QueryFilter("username", Operator.ILikeAll, patterns)).Value;

    [TestMethod]
    public void PrepareFilter_ShouldRenderQuotedPatternList_GivenILikeAll() =>
        Render(new List<string> { "%a%", "%o%" }).Should().Be("ilike(all).{\"*a*\",\"*o*\"}");

    [TestMethod]
    public void QueryFilter_ShouldRejectACriterionThatIsNotAList_GivenILikeAll()
    {
        var act = () => new QueryFilter("username", Operator.ILikeAll, "%a%");
        act.Should().Throw<PostgrestException>().Which.Reason.Should().Be(FailureHint.Reason.InvalidArgument,
            "ilike(all) takes a list of patterns, like the other list-valued operators");
    }
}
