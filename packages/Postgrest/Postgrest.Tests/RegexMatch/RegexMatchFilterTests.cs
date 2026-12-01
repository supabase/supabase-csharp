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

namespace Postgrest.Tests.RegexMatch;

/// <summary>
///     <see cref="Operator.RegexMatch" /> selecting rows against a live PostgREST. Other E2E classes add users to
///     the shared table, so each test compares with the same regex applied in memory instead of a fixed list.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class RegexMatchFilterTests
{
    private static async Task<List<string>> AllUsernames() =>
        (await LocalStack.Client().Table<User>().Get()).Models.Select(user => user.Username!).ToList();

    private static async Task<List<string>> Matching(string pattern) =>
        (await LocalStack.Client().Table<User>().Filter("username", Operator.RegexMatch, pattern).Get())
        .Models.Select(user => user.Username!).ToList();

    private static IEnumerable<string> MatchingInMemory(IEnumerable<string> usernames, string pattern) =>
        usernames.Where(name => Regex.IsMatch(name, pattern));

    [TestMethod]
    public async Task RegexMatch_ShouldSelectRowsMatchingThePattern() =>
        (await Matching("^(kiwi|drag)")).Should()
        .BeEquivalentTo(MatchingInMemory(await AllUsernames(), "^(kiwi|drag)"))
        .And.Contain("kiwicopple").And.Contain("dragarcia");

    [TestMethod]
    public async Task RegexMatch_ShouldBeCaseSensitive() =>
        (await Matching("^KIWI")).Should().BeEmpty("match is the case-sensitive ~ operator");

    [TestMethod]
    public async Task RegexMatch_ShouldSendThePercentSignVerbatim() =>
        (await Matching("%")).Should().BeEmpty("a regex is not a LIKE pattern, so % is not a wildcard");

    [TestMethod]
    public async Task RegexMatch_ShouldThrow_GivenAnInvalidPattern()
    {
        var act = () => Matching("[");
        await act.Should().ThrowAsync<PostgrestException>();
    }

    [TestMethod]
    public async Task Not_ShouldExcludeRowsMatchingThePattern()
    {
        var rows = await LocalStack.Client().Table<User>().Not("username", Operator.RegexMatch, "^k").Get();
        var all = await AllUsernames();
        rows.Models.Select(user => user.Username).Should().BeEquivalentTo(all.Except(MatchingInMemory(all, "^k")));
    }
}
