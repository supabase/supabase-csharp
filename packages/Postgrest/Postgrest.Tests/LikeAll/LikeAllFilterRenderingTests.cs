using System.Collections.Generic;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.LikeAll;

/// <summary>
///     How a <see cref="Operator.LikeAll" /> filter renders onto the PostgREST wire as <c>like(all).{...}</c>.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class LikeAllFilterRenderingTests
{
    private static string Render(IList<string> patterns) =>
        ((Table<User>) new Client("http://localhost:54321/rest/v1").Table<User>())
        .PrepareFilter(new QueryFilter("username", Operator.LikeAll, patterns)).Value;

    [TestMethod]
    public void PrepareFilter_ShouldRenderQuotedPatternList_GivenLikeAll() =>
        Render(new List<string> { "%a%", "%o%" }).Should().Be("like(all).{\"*a*\",\"*o*\"}");

    [TestMethod]
    public void QueryFilter_ShouldRejectACriterionThatIsNotAList_GivenLikeAll()
    {
        var act = () => new QueryFilter("username", Operator.LikeAll, "%a%");
        act.Should().Throw<PostgrestException>().Which.Reason.Should().Be(FailureHint.Reason.InvalidArgument,
            "like(all) takes a list of patterns, like the other list-valued operators");
    }
}
