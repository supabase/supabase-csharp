using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.ILikeAny;

/// <summary>
///     <see cref="Operator.ILikeAny" /> selecting rows against a live PostgREST. Other E2E classes add users to
///     the shared table, so each test compares with the same predicate applied in memory instead of a fixed list.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class ILikeAnyFilterTests
{
    private static async Task<List<string>> AllUsernames() =>
        (await LocalStack.Client().Table<User>().Get()).Models.Select(user => user.Username!).ToList();

    private static async Task<List<string>> Matching(IList<string> patterns) =>
        (await LocalStack.Client().Table<User>().Filter("username", Operator.ILikeAny, patterns).Get())
        .Models.Select(user => user.Username!).ToList();

    private static bool StartsWithAny(string name, params string[] prefixes) =>
        prefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    [TestMethod]
    public async Task ILikeAny_ShouldSelectRowsMatchingAnyPatternIgnoringCase() =>
        (await Matching(new List<string> { "KIWI%", "Dragar%" })).Should()
        .BeEquivalentTo((await AllUsernames()).Where(name => StartsWithAny(name, "kiwi", "dragar")))
        .And.Contain("kiwicopple").And.Contain("dragarcia");

    [TestMethod]
    public async Task ILikeAny_ShouldMatchNothing_GivenNoPatterns() =>
        (await Matching(new List<string>())).Should().BeEmpty("PostgREST answers an empty ilike(any) list with no rows");

    [TestMethod]
    public async Task ILikeAny_ShouldKeepACommaInsideOnePattern_GivenQuotedItems() =>
        (await Matching(new List<string> { "KIWI,COPPLE" })).Should().BeEmpty();

    [TestMethod]
    public async Task Not_ShouldExcludeRowsMatchingAnyPatternIgnoringCase()
    {
        var rows = await LocalStack.Client().Table<User>()
            .Not("username", Operator.ILikeAny, new List<string> { "KIWI%", "Dragar%" }).Get();
        rows.Models.Select(user => user.Username).Should()
            .BeEquivalentTo((await AllUsernames()).Where(name => !StartsWithAny(name, "kiwi", "dragar")));
    }
}
