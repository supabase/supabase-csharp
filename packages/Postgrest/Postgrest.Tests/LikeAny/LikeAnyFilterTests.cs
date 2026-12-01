using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.LikeAny;

/// <summary>
///     <see cref="Operator.LikeAny" /> selecting rows against a live PostgREST. Other E2E classes add users to
///     the shared table, so each test compares with the same predicate applied in memory instead of a fixed list.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class LikeAnyFilterTests
{
    private static async Task<List<string>> AllUsernames() =>
        (await LocalStack.Client().Table<User>().Get()).Models.Select(user => user.Username!).ToList();

    private static async Task<List<string>> Matching(IList<string> patterns) =>
        (await LocalStack.Client().Table<User>().Filter("username", Operator.LikeAny, patterns).Get())
        .Models.Select(user => user.Username!).ToList();

    private static List<string> StartingWith(IEnumerable<string> usernames, params string[] prefixes) =>
        usernames.Where(name => prefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))).ToList();

    [TestMethod]
    public async Task LikeAny_ShouldSelectRowsMatchingAnyPattern() =>
        (await Matching(new List<string> { "kiwi%", "dragar%" })).Should()
        .BeEquivalentTo(StartingWith(await AllUsernames(), "kiwi", "dragar"))
        .And.Contain("kiwicopple").And.Contain("dragarcia");

    [TestMethod]
    public async Task LikeAny_ShouldTranslatePercentToTheServerWildcard_GivenQuotedItems() =>
        (await Matching(new List<string> { "%copple" })).Should().Contain("kiwicopple")
        .And.OnlyContain(name => name.EndsWith("copple", StringComparison.Ordinal));

    [TestMethod]
    public async Task LikeAny_ShouldBeCaseSensitive() =>
        (await Matching(new List<string> { "KIWI%" })).Should().BeEmpty();

    [TestMethod]
    public async Task LikeAny_ShouldMatchNothing_GivenNoPatterns() =>
        (await Matching(new List<string>())).Should().BeEmpty("PostgREST answers an empty like(any) list with no rows");

    [TestMethod]
    public async Task LikeAny_ShouldKeepACommaInsideOnePattern_GivenQuotedItems() =>
        (await Matching(new List<string> { "kiwi,copple" })).Should().BeEmpty();

    [TestMethod]
    public async Task Not_ShouldExcludeRowsMatchingAnyPattern()
    {
        var rows = await LocalStack.Client().Table<User>()
            .Not("username", Operator.LikeAny, new List<string> { "kiwi%", "dragar%" }).Get();
        var all = await AllUsernames();
        rows.Models.Select(user => user.Username).Should()
            .BeEquivalentTo(all.Except(StartingWith(all, "kiwi", "dragar")));
    }
}
