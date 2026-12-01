using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest.Exceptions;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.RawFilter;

/// <summary>
///     A raw <c>Filter(column, op, criterion)</c> selecting rows against a live PostgREST. Other E2E classes add
///     users to the shared table, so each test compares with the same predicate applied in memory.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class RawFilterTests
{
    private static readonly string[] Picked = { "kiwicopple", "dragarcia" };
    private const string PickedList = "(\"kiwicopple\",\"dragarcia\")";

    private static async Task<List<string>> AllUsernames() =>
        (await LocalStack.Client().Table<User>().Get()).Models.Select(user => user.Username!).ToList();

    [TestMethod]
    public async Task Filter_ShouldSelectRowsMatchingTheRawFilter() =>
        (await LocalStack.Client().Table<User>().Filter("username", "in", PickedList).Get()).Models
        .Select(user => user.Username).Should().BeEquivalentTo(Picked);

    [TestMethod]
    public async Task Filter_ShouldExcludeRowsMatchingTheRawFilter_GivenANegatedOperator() =>
        (await LocalStack.Client().Table<User>().Filter("username", "not.in", PickedList).Get()).Models
        .Select(user => user.Username).Should().BeEquivalentTo((await AllUsernames()).Except(Picked));

    [TestMethod]
    public async Task Filter_ShouldThrow_GivenAnOperatorPostgrestDoesNotKnow()
    {
        var act = () => LocalStack.Client().Table<User>().Filter("username", "bogus", "x").Get();
        await act.Should().ThrowAsync<PostgrestException>();
    }

    [TestMethod]
    public async Task Filter_ShouldNarrowTheRowsOfAFunctionCall()
    {
        var online = await LocalStack.Client().Table<User>().Filter("status", Operator.Equals, "ONLINE").Get();
        (await LocalStack.Client().CallFunction<User>("list_users_by_status", new { wanted_status = "ONLINE" })
                .Filter("username", "match", "^s").Get()).Models.Select(user => user.Username).Should()
            .BeEquivalentTo(online.Models.Select(user => user.Username)
                .Where(name => name!.StartsWith("s", StringComparison.Ordinal)));
    }
}
