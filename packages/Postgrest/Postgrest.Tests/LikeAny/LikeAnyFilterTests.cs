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
///     <see cref="Operator.LikeAny" /> selecting rows against a live PostgREST.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class LikeAnyFilterTests
{
    private static async Task<IEnumerable<string>> Usernames(IList<string> patterns) =>
        (await LocalStack.Client().Table<User>().Filter("username", Operator.LikeAny, patterns).Get())
        .Models.Select(user => user.Username!).OrderBy(name => name);

    [TestMethod]
    public async Task LikeAny_ShouldSelectRowsMatchingAnyPattern() =>
        (await Usernames(new List<string> { "kiwi%", "supa%" })).Should().Equal("kiwicopple", "supabot");

    [TestMethod]
    public async Task LikeAny_ShouldTranslatePercentToTheServerWildcard_GivenQuotedItems() =>
        (await Usernames(new List<string> { "%bot" })).Should().Equal("supabot");

    [TestMethod]
    public async Task LikeAny_ShouldBeCaseSensitive() =>
        (await Usernames(new List<string> { "SUPA%" })).Should().BeEmpty();

    [TestMethod]
    public async Task LikeAny_ShouldMatchNothing_GivenNoPatterns() =>
        (await Usernames(new List<string>())).Should().BeEmpty("PostgREST answers an empty like(any) list with no rows");

    [TestMethod]
    public async Task LikeAny_ShouldKeepACommaInsideOnePattern_GivenQuotedItems() =>
        (await Usernames(new List<string> { "kiwi,copple" })).Should().BeEmpty();

    [TestMethod]
    public async Task Not_ShouldExcludeRowsMatchingAnyPattern()
    {
        var rows = await LocalStack.Client().Table<User>()
            .Not("username", Operator.LikeAny, new List<string> { "kiwi%", "supa%" }).Get();
        rows.Models.Select(user => user.Username).Should().BeEquivalentTo("awailas", "acupofjose", "dragarcia");
    }
}
