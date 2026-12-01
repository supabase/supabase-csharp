using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest.CallFunction;
using Supabase.Postgrest.Exceptions;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.CallFunction;

/// <summary>
///     A chained call of <c>list_users_by_status</c> against a live PostgREST. Other E2E classes add users to the
///     shared table, so each test compares with the same query applied in memory to the table.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class CallFunctionTests
{
    private static readonly object OnlineArguments = new { wanted_status = "ONLINE" };

    private static async Task<User[]> OnlineUsers() =>
        (await LocalStack.Client().Table<User>().Filter("status", Operator.Equals, "ONLINE").Get()).Models.ToArray();

    private static IPostgrestFunctionCall<User> Online() =>
        LocalStack.Client().CallFunction<User>("list_users_by_status", OnlineArguments);

    [TestMethod]
    public async Task Get_ShouldReturnTheRowsOfTheFunction() =>
        (await Online().Get()).Models.Select(user => user.Username).Should()
            .BeEquivalentTo((await OnlineUsers()).Select(user => user.Username));

    [TestMethod]
    public async Task Filter_ShouldNarrowTheRowsOfTheFunction() =>
        (await Online().Filter("username", Operator.ILike, "s%").Get()).Models.Select(user => user.Username).Should()
            .BeEquivalentTo((await OnlineUsers()).Select(user => user.Username)
                .Where(name => name!.StartsWith("s", StringComparison.OrdinalIgnoreCase)));

    [TestMethod]
    public async Task Order_ShouldSortAndLimitTheRowsOfTheFunction() =>
        (await Online().Order("username", Ordering.Ascending).Limit(2).Get()).Models.Select(user => user.Username)
        .Should().Equal((await LocalStack.Client().Table<User>().Filter("status", Operator.Equals, "ONLINE")
            .Order("username", Ordering.Ascending).Limit(2).Get()).Models.Select(user => user.Username));

    [TestMethod]
    public async Task Select_ShouldKeepOnlyTheColumns()
    {
        var rows = (await Online().Select("username").Limit(1).Get()).Models;
        rows.Should().ContainSingle().Which.Status.Should().BeNull("only the username column was selected");
    }

    [TestMethod]
    public async Task Single_ShouldReturnTheMatchingRow()
    {
        var expected = (await OnlineUsers()).First().Username;
        (await Online().Filter("username", Operator.Equals, expected).Single())!.Username.Should().Be(expected);
    }

    [TestMethod]
    public async Task SingleOrThrowAsync_ShouldReturnTheMatchingRow()
    {
        var expected = (await OnlineUsers()).First().Username;
        (await Online().Filter("username", Operator.Equals, expected).SingleOrThrowAsync()).Username.Should().Be(expected);
    }

    [TestMethod]
    public async Task SingleOrThrowAsync_ShouldThrowUnexpectedRowCount_GivenNoMatch()
    {
        var act = () => Online().Filter("username", Operator.Equals, "nobody-here").SingleOrThrowAsync();
        (await act.Should().ThrowAsync<PostgrestException>()).Which.Reason.Should().Be(FailureHint.Reason.UnexpectedRowCount);
    }

    [TestMethod]
    public async Task Count_ShouldCountTheRowsOfTheFunction() =>
        (await Online().Count(CountType.Exact)).Should().Be((await OnlineUsers()).Length);

    [TestMethod]
    public async Task Get_ShouldThrowTheServerFailure_GivenAnUnknownFunction()
    {
        var act = () => LocalStack.Client().CallFunction<User>("no_such_function").Get();
        (await act.Should().ThrowAsync<PostgrestException>()).Which.StatusCode.Should().Be(404);
    }
}
