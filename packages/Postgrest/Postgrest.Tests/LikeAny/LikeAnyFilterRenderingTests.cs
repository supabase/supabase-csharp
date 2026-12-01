using System.Collections.Generic;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.LikeAny;

/// <summary>
///     How a <see cref="Operator.LikeAny" /> filter renders onto the PostgREST wire as <c>like(any).{...}</c>.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class LikeAnyFilterRenderingTests
{
    private static string Render(IList<string> patterns) =>
        ((Table<User>) new Client("http://localhost:54321/rest/v1").Table<User>())
        .PrepareFilter(new QueryFilter("username", Operator.LikeAny, patterns)).Value;

    [TestMethod]
    public void PrepareFilter_ShouldRenderQuotedPatternList_GivenLikeAny() =>
        Render(new List<string> { "super*", "kiwi*" }).Should().Be("like(any).{\"super*\",\"kiwi*\"}");

    [TestMethod]
    public void PrepareFilter_ShouldTranslatePercentWildcards_GivenLikeAny() =>
        Render(new List<string> { "%bot" }).Should().Be("like(any).{\"*bot\"}");

    [TestMethod]
    public void PrepareFilter_ShouldKeepSeparatorsInsideTheItem_GivenCommaAndBracesInAPattern() =>
        Render(new List<string> { "a,b}" }).Should().Be("like(any).{\"a,b}\"}");

    [TestMethod]
    public void PrepareFilter_ShouldEscapeQuotesAndBackslashes_GivenLikeAny() =>
        Render(new List<string> { "a\"b\\c" }).Should().Be("like(any).{\"a\\\"b\\\\c\"}");

    [TestMethod]
    public void PrepareFilter_ShouldRenderEmptyBraces_GivenNoPatterns() =>
        Render(new List<string>()).Should().Be("like(any).{}");

    [TestMethod]
    public void PrepareFilter_ShouldRenderAnEmptyItem_GivenANullPattern() =>
        Render(new List<string> { null! }).Should().Be("like(any).{\"\"}");

    [TestMethod]
    public void QueryFilter_ShouldRejectACriterionThatIsNotAList_GivenLikeAny()
    {
        var act = () => new QueryFilter("username", Operator.LikeAny, "super%");
        act.Should().Throw<PostgrestException>().Which.Reason.Should().Be(FailureHint.Reason.InvalidArgument,
            "like(any) takes a list of patterns, like the other list-valued operators");
    }
}
