using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.ILikeAll;

/// <summary>
///     <see cref="Operator.ILikeAll" /> selecting rows against a live PostgREST. Other E2E classes add users to
///     the shared table, so each test compares with the same predicate applied in memory instead of a fixed list.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class ILikeAllFilterTests
{
    private static async Task<List<string>> AllUsernames() =>
        (await LocalStack.Client().Table<User>().Get()).Models.Select(user => user.Username!).ToList();

    private static async Task<List<string>> Matching(IList<string> patterns) =>
        (await LocalStack.Client().Table<User>().Filter("username", Operator.ILikeAll, patterns).Get())
        .Models.Select(user => user.Username!).ToList();

    private static bool ContainsAll(string name, params string[] parts) =>
        parts.All(part => name.Contains(part, StringComparison.OrdinalIgnoreCase));

    [TestMethod]
    public async Task ILikeAll_ShouldSelectRowsMatchingEveryPatternIgnoringCase() =>
        (await Matching(new List<string> { "%A%", "%O%" })).Should()
        .BeEquivalentTo((await AllUsernames()).Where(name => ContainsAll(name, "a", "o")))
        .And.Contain("supabot");

    [TestMethod]
    public async Task ILikeAll_ShouldExcludeRowsMatchingOnlySomePatterns() =>
        (await Matching(new List<string> { "%A%", "%O%" })).Should().NotContain("awailas");

    [TestMethod]
    public async Task ILikeAll_ShouldKeepACommaInsideOnePattern_GivenQuotedItems() =>
        (await Matching(new List<string> { "%a%", "KIWI,COPPLE" })).Should().BeEmpty();

    [TestMethod]
    public async Task ILikeAll_ShouldMatchEveryRow_GivenNoPatterns() =>
        (await Matching(new List<string>())).Should()
        .BeEquivalentTo(await AllUsernames(), "PostgREST answers an empty ilike(all) list with every row");

    [TestMethod]
    public async Task Not_ShouldExcludeRowsMatchingEveryPatternIgnoringCase()
    {
        var rows = await LocalStack.Client().Table<User>()
            .Not("username", Operator.ILikeAll, new List<string> { "%A%", "%O%" }).Get();
        rows.Models.Select(user => user.Username).Should()
            .BeEquivalentTo((await AllUsernames()).Where(name => !ContainsAll(name, "a", "o")));
    }
}
