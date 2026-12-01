using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest.Exceptions;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.RegexIMatch;

/// <summary>
///     <see cref="Operator.RegexIMatch" /> selecting rows against a live PostgREST. Other E2E classes add users to
///     the shared table, so each test compares with the same regex applied in memory instead of a fixed list.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class RegexIMatchFilterTests
{
    private static async Task<List<string>> AllUsernames() =>
        (await LocalStack.Client().Table<User>().Get()).Models.Select(user => user.Username!).ToList();

    private static async Task<List<string>> Matching(string pattern) =>
        (await LocalStack.Client().Table<User>().Filter("username", Operator.RegexIMatch, pattern).Get())
        .Models.Select(user => user.Username!).ToList();

    private static IEnumerable<string> MatchingInMemory(IEnumerable<string> usernames, string pattern) =>
        usernames.Where(name => Regex.IsMatch(name, pattern, RegexOptions.IgnoreCase));

    [TestMethod]
    public async Task RegexIMatch_ShouldSelectRowsMatchingThePatternIgnoringCase() =>
        (await Matching("^(KIWI|DRAG)")).Should()
        .BeEquivalentTo(MatchingInMemory(await AllUsernames(), "^(KIWI|DRAG)"))
        .And.Contain("kiwicopple").And.Contain("dragarcia");

    [TestMethod]
    public async Task RegexIMatch_ShouldSendThePercentSignVerbatim() =>
        (await Matching("%")).Should().BeEmpty("a regex is not a LIKE pattern, so % is not a wildcard");

    [TestMethod]
    public async Task RegexIMatch_ShouldThrow_GivenAnInvalidPattern()
    {
        var act = () => Matching("[");
        await act.Should().ThrowAsync<PostgrestException>();
    }

    [TestMethod]
    public async Task Not_ShouldExcludeRowsMatchingThePatternIgnoringCase()
    {
        var rows = await LocalStack.Client().Table<User>().Not("username", Operator.RegexIMatch, "^K").Get();
        var all = await AllUsernames();
        rows.Models.Select(user => user.Username).Should().BeEquivalentTo(all.Except(MatchingInMemory(all, "^K")));
    }
}
