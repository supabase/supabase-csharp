using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.CallTypedFunction;

/// <summary>
///     The request a typed function call puts on the wire: a POST to the function's route with its arguments as the
///     JSON body, in its own schema, and the calls rejected before any request.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class TypedFunctionCallRequestTests : RequestApprovalFixture
{
    private static readonly IReadOnlyDictionary<string, object?> Arguments = new Dictionary<string, object?>
    {
        ["wanted_status"] = "ONLINE",
        ["since"] = new DateTime(2026, 12, 8, 9, 30, 0, DateTimeKind.Utc),
        ["note"] = null
    };

    [TestMethod]
    public async Task CallFunctionAsync_ShouldPostTheArgumentsAsTheBody()
    {
        await this.Client.CallFunctionAsync(new ValueFunction<IReadOnlyList<long>>("count_users_with_status", Arguments));
        await this.Verify(this.EmittedRequestBody).UseDirectory("Data");
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldPostToTheFunctionRoute()
    {
        await this.Client.CallFunctionAsync(new ValueFunction<IReadOnlyList<long>>("count_users_with_status", Arguments));
        (this.EmittedRequestMethod, this.EmittedRequestPath).Should().Be(("POST", "/rpc/count_users_with_status"));
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldSendNoBody_GivenNoArgument()
    {
        await this.Client.CallFunctionAsync(new ValueFunction<IReadOnlyList<long>>("count_users", NoArguments.Value));
        this.EmittedRequestBody.Should().BeNullOrEmpty("a function called without arguments takes their defaults");
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldTargetTheClientSchema_GivenNoSchema()
    {
        await this.Client.CallFunctionAsync(new ValueFunction<IReadOnlyList<long>>("count_users", NoArguments.Value));
        this.EmittedRequestHeader("Content-Profile").Should().Be("public");
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldTargetTheFunctionSchema_GivenASchema()
    {
        await this.Client.CallFunctionAsync(new ValueFunction<IReadOnlyList<long>>("count_users", NoArguments.Value, "personal"));
        this.EmittedRequestHeader("Content-Profile").Should().Be("personal");
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldTargetTheScopedSchema_GivenAClientScopedToASchema()
    {
        await this.Client.WithSchema("inventory").CallFunctionAsync(new ValueFunction<IReadOnlyList<long>>("count_users", NoArguments.Value, "personal"));
        this.EmittedRequestHeader("Content-Profile").Should().Be("inventory", "a scoped client targets its schema, as for tables");
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldSendTheHeadersOfTheClient()
    {
        this.Client.GetHeaders = () => new Dictionary<string, string> { ["X-Request-Origin"] = "typed-call" };
        await this.Client.CallFunctionAsync(new ValueFunction<IReadOnlyList<long>>("count_users", NoArguments.Value));
        this.EmittedRequestHeader("X-Request-Origin").Should().Be("typed-call");
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldEscapeTheFunctionNameAsOneSegment_GivenReservedCharacters()
    {
        await this.Client.CallFunctionAsync(new ValueFunction<IReadOnlyList<long>>("a b/c", NoArguments.Value));
        this.EmittedRequestPath.Should().Be("/rpc/a%20b%2Fc");
    }

    [TestMethod]
    public async Task ExecuteFunctionAsync_ShouldPostTheArgumentsToTheFunctionRouteOfItsSchema()
    {
        await this.Client.ExecuteFunctionAsync(new VoidFunction("require_positive", new Dictionary<string, object?> { ["value"] = 1 }, "personal"));
        (this.EmittedRequestPath, this.EmittedRequestBody, this.EmittedRequestHeader("Content-Profile"))
            .Should().Be(("/rpc/require_positive", """{"value":1}""", "personal"));
    }

    [TestMethod]
    public async Task CallFunction_ShouldPostTheArgumentsToTheFunctionRouteOfItsSchema()
    {
        await this.Client.CallFunction(new RowsFunction<User>("list_users_by_status", new Dictionary<string, object?> { ["wanted_status"] = "ONLINE" }, "personal")).Get();
        (this.EmittedRequestPath, this.EmittedRequestBody, this.EmittedRequestHeader("Content-Profile"))
            .Should().Be(("/rpc/list_users_by_status", """{"wanted_status":"ONLINE"}""", "personal"));
    }

    [TestMethod]
    public async Task CallFunction_ShouldSendTheFiltersAndModifiersAsQueryParameters()
    {
        await this.Client.CallFunction(new RowsFunction<User>("list_users_by_status", NoArguments.Value))
            .Filter("username", Operator.ILike, "s%").Order("username", Ordering.Ascending).Get();
        (this.EmittedRequestQuery["username"], this.EmittedRequestQuery["order"]).Should().Be(("ilike.s*", "username.asc.nullsfirst"));
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldThrowBeforeAnyRequest_GivenNoFunction()
    {
        await this.Client.Invoking(client => client.CallFunctionAsync<IReadOnlyList<long>>(null!)).Should().ThrowAsync<ArgumentNullException>()
            .WithParameterName("function");
        this.EmittedRequestCount.Should().Be(0);
    }

    [TestMethod]
    public async Task ExecuteFunctionAsync_ShouldThrowBeforeAnyRequest_GivenNoFunction()
    {
        await this.Client.Invoking(client => client.ExecuteFunctionAsync(null!)).Should().ThrowAsync<ArgumentNullException>()
            .WithParameterName("function");
        this.EmittedRequestCount.Should().Be(0);
    }

    [TestMethod]
    public void CallFunction_ShouldThrow_GivenNoFunction() =>
        this.Client.Invoking(client => client.CallFunction<User>(null!)).Should().Throw<ArgumentNullException>()
            .WithParameterName("function");

    [TestMethod]
    public async Task CallFunctionAsync_ShouldThrowBeforeAnyRequest_GivenNoArguments()
    {
        await this.Client.Invoking(client => client.CallFunctionAsync(new ValueFunction<IReadOnlyList<long>>("f", null!)))
            .Should().ThrowAsync<ArgumentNullException>().WithParameterName("function");
        this.EmittedRequestCount.Should().Be(0);
    }

    [TestMethod]
    public void CallFunction_ShouldThrow_GivenNoArguments() =>
        this.Client.Invoking(client => client.CallFunction(new RowsFunction<User>("f", null!)))
            .Should().Throw<ArgumentNullException>().WithParameterName("function");

    [TestMethod]
    public async Task ExecuteFunctionAsync_ShouldThrowBeforeAnyRequest_GivenAFunctionNameThatIsNotOneSegment()
    {
        await this.Client.Invoking(client => client.ExecuteFunctionAsync(new VoidFunction("..", NoArguments.Value)))
            .Should().ThrowAsync<ArgumentException>();
        this.EmittedRequestCount.Should().Be(0);
    }

    [TestMethod]
    public void CallFunction_ShouldThrow_GivenAFunctionNameThatIsNotOneSegment() =>
        this.Client.Invoking(client => client.CallFunction(new RowsFunction<User>(" ", NoArguments.Value)))
            .Should().Throw<ArgumentException>();
}
