using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest.Exceptions;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.CallTypedFunction;

/// <summary>
///     Calls of database functions through typed function calls against a live PostgREST: rows, a value, a set of
///     values, no result, a defaulted argument and a function of another schema. Other E2E classes add users to the
///     shared tables, so each test compares with the same query applied to the table.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class TypedFunctionCallTests
{
    private static readonly IReadOnlyDictionary<string, object?> Online = new Dictionary<string, object?> { ["wanted_status"] = "ONLINE" };

    private static async Task<List<string?>> OnlineUsernames() =>
        (await LocalStack.Client().Table<User>().Filter("status", Operator.Equals, "ONLINE")
            .Order("username", Ordering.Ascending).Get()).Models.Select(user => user.Username).ToList();

    [TestMethod]
    public async Task CallFunction_ShouldReturnTheRowsOfTheFunction() =>
        (await LocalStack.Client().CallFunction(new RowsFunction<User>("list_users_by_status", Online))
            .Order("username", Ordering.Ascending).Get()).Models.Select(user => user.Username)
        .Should().Equal(await OnlineUsernames());

    [TestMethod]
    public async Task CallFunctionAsync_ShouldReturnEachValue_GivenASetOfValues() =>
        (await LocalStack.Client().CallFunctionAsync(new ValueFunction<IReadOnlyList<string>>("usernames_with_status", Online)))
        .Should().Equal(await OnlineUsernames());

    [TestMethod]
    public async Task CallFunctionAsync_ShouldReturnTheValue_GivenAnArgument() =>
        (await LocalStack.Client().CallFunctionAsync(new ValueFunction<long>("count_users_with_status", Online)))
        .Should().Be((await OnlineUsernames()).Count);

    [TestMethod]
    public async Task CallFunctionAsync_ShouldApplyTheDefault_GivenAnArgumentLeftOut() =>
        (await LocalStack.Client().CallFunctionAsync(new ValueFunction<long>("count_users_with_status", NoArguments.Value)))
        .Should().Be(await LocalStack.Client().Table<User>().Count(CountType.Exact));

    [TestMethod]
    public async Task CallFunctionAsync_ShouldCallTheFunctionOfItsSchema_GivenASchema() =>
        (await LocalStack.Client().CallFunctionAsync(new ValueFunction<long>("count_users", NoArguments.Value, "personal")))
        .Should().Be(await LocalStack.Client().Table<PersonalUser>().Count(CountType.Exact));

    [TestMethod]
    public async Task CallFunctionAsync_ShouldThrowUndefinedFunction_GivenAFunctionOfAnotherSchema() =>
        (await LocalStack.Client().Invoking(client => client.CallFunctionAsync(new ValueFunction<long>("count_users", NoArguments.Value)))
            .Should().ThrowAsync<PostgrestException>()).Which.Reason.Should().Be(FailureHint.Reason.UndefinedFunction);

    [TestMethod]
    public Task ExecuteFunctionAsync_ShouldComplete_GivenAFunctionThatReturnsNothing() =>
        LocalStack.Client().Invoking(client => client.ExecuteFunctionAsync(
                new VoidFunction("require_positive", new Dictionary<string, object?> { ["value"] = 1 })))
            .Should().NotThrowAsync();

    [TestMethod]
    public async Task ExecuteFunctionAsync_ShouldThrowTheServerFailure_GivenArgumentsTheFunctionRejects() =>
        (await LocalStack.Client().Invoking(client => client.ExecuteFunctionAsync(
                new VoidFunction("require_positive", new Dictionary<string, object?> { ["value"] = -1 })))
            .Should().ThrowAsync<PostgrestException>()).Which.StatusCode.Should().Be(400);
}
