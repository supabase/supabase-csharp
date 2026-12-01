using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.LikeAll;

/// <summary>
///     <see cref="Operator.LikeAll" /> selecting rows against a live PostgREST. Other E2E classes add users to
///     the shared table, so each test compares with the same predicate applied in memory instead of a fixed list.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class LikeAllFilterTests
{
    private static async Task<List<string>> AllUsernames() =>
        (await LocalStack.Client().Table<User>().Get()).Models.Select(user => user.Username!).ToList();

    private static async Task<List<string>> Matching(IList<string> patterns) =>
        (await LocalStack.Client().Table<User>().Filter("username", Operator.LikeAll, patterns).Get())
        .Models.Select(user => user.Username!).ToList();

    private static bool ContainsAll(string name, params string[] parts) =>
        parts.All(part => name.Contains(part, StringComparison.Ordinal));

    [TestMethod]
    public async Task LikeAll_ShouldSelectRowsMatchingEveryPattern() =>
        (await Matching(new List<string> { "%a%", "%o%" })).Should()
        .BeEquivalentTo((await AllUsernames()).Where(name => ContainsAll(name, "a", "o")))
        .And.Contain("supabot");

    [TestMethod]
    public async Task LikeAll_ShouldExcludeRowsMatchingOnlySomePatterns() =>
        (await Matching(new List<string> { "%a%", "%o%" })).Should().NotContain("awailas");

    [TestMethod]
    public async Task LikeAll_ShouldBeCaseSensitive() =>
        (await Matching(new List<string> { "%A%", "%O%" })).Should().BeEmpty();

    [TestMethod]
    public async Task LikeAll_ShouldKeepACommaInsideOnePattern_GivenQuotedItems() =>
        (await Matching(new List<string> { "%a%", "kiwi,copple" })).Should().BeEmpty();

    [TestMethod]
    public async Task LikeAll_ShouldMatchEveryRow_GivenNoPatterns() =>
        (await Matching(new List<string>())).Should()
        .BeEquivalentTo(await AllUsernames(), "PostgREST answers an empty like(all) list with every row");

    [TestMethod]
    public async Task Not_ShouldExcludeRowsMatchingEveryPattern()
    {
        var rows = await LocalStack.Client().Table<User>()
            .Not("username", Operator.LikeAll, new List<string> { "%a%", "%o%" }).Get();
        rows.Models.Select(user => user.Username).Should()
            .BeEquivalentTo((await AllUsernames()).Where(name => !ContainsAll(name, "a", "o")));
    }
}
