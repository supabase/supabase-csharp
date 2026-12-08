using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using Supabase.TestSupport;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Postgrest.Tests.CallTypedFunction;

/// <summary>
///     What a typed function call hands back for each answer the server gives: a value, a set of values, rows,
///     nothing, and the failure mapping.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class TypedFunctionCallResultTests
{
    private const string UnknownFunctionBody =
        """{"code":"PGRST202","details":null,"hint":null,"message":"Could not find the function public.nope in the schema cache"}""";

    private WireMockServer server = null!;
    private Client client = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.client = new Client(this.server.Url!, new ClientOptions());
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    private void RespondWith(int status, string body) =>
        this.server.Given(Request.Create().UsingAnyMethod()).RespondWith(Response.Create().WithStatusCode(status)
            .WithHeader("Content-Type", "application/json").WithBody(body));

    private static ValueFunction<TResult> Returning<TResult>() => new("f", NoArguments.Value);

    [TestMethod]
    public async Task CallFunctionAsync_ShouldReadTheValue()
    {
        this.RespondWith(200, "42");
        (await this.client.CallFunctionAsync(Returning<long>())).Should().Be(42);
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldReadEachValue_GivenASetOfValues()
    {
        this.RespondWith(200, """["ann",null,"bob"]""");
        (await this.client.CallFunctionAsync(Returning<IReadOnlyList<string?>>())).Should().Equal("ann", null, "bob");
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldReadNull_GivenNull()
    {
        this.RespondWith(200, "null");
        (await this.client.CallFunctionAsync(Returning<long?>())).Should().BeNull();
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldReadTheDefault_GivenNoContent()
    {
        this.RespondWith(204, string.Empty);
        (await this.client.CallFunctionAsync(Returning<long?>())).Should().BeNull();
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldReadTheDateTheWayAColumnIs()
    {
        this.RespondWith(200, "\"2026-12-08T09:30:00\"");
        (await this.client.CallFunctionAsync(Returning<DateTime>())).Should().Be(new DateTime(2026, 12, 8, 9, 30, 0));
    }

    [TestMethod]
    public async Task CallFunction_ShouldHydrateTheRows()
    {
        this.RespondWith(200, """[{"username":"supabot"},{"username":"awailas"}]""");
        (await this.client.CallFunction(new RowsFunction<User>("f", NoArguments.Value)).Get()).Models
            .Select(user => user.Username).Should().Equal("supabot", "awailas");
    }

    [TestMethod]
    public async Task ExecuteFunctionAsync_ShouldIgnoreTheBody()
    {
        this.RespondWith(200, """{"unexpected":true}""");
        await this.client.Invoking(sut => sut.ExecuteFunctionAsync(new VoidFunction("f", NoArguments.Value))).Should().NotThrowAsync();
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldThrowUndefinedFunction_GivenAnUnknownFunction()
    {
        this.RespondWith(404, UnknownFunctionBody);
        (await this.client.Invoking(sut => sut.CallFunctionAsync(Returning<long>())).Should().ThrowAsync<PostgrestException>())
            .Which.Reason.Should().Be(FailureHint.Reason.UndefinedFunction);
    }

    [TestMethod]
    public async Task ExecuteFunctionAsync_ShouldThrowUndefinedFunction_GivenAnUnknownFunction()
    {
        this.RespondWith(404, UnknownFunctionBody);
        (await this.client.Invoking(sut => sut.ExecuteFunctionAsync(new VoidFunction("f", NoArguments.Value)))
            .Should().ThrowAsync<PostgrestException>()).Which.Reason.Should().Be(FailureHint.Reason.UndefinedFunction);
    }

    [TestMethod]
    public async Task CallFunctionAsync_ShouldStopTheRequest_GivenACancelledToken()
    {
        this.RespondWith(200, "42");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await this.client.Invoking(sut => sut.CallFunctionAsync(Returning<long>(), cancellation.Token))
            .Should().ThrowAsync<OperationCanceledException>("the token reaches the HTTP call");
    }

    [TestMethod]
    public async Task ExecuteFunctionAsync_ShouldStopTheRequest_GivenACancelledToken()
    {
        this.RespondWith(200, string.Empty);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await this.client.Invoking(sut => sut.ExecuteFunctionAsync(new VoidFunction("f", NoArguments.Value), cancellation.Token))
            .Should().ThrowAsync<OperationCanceledException>("the token reaches the HTTP call");
    }

    [TestMethod]
    public void CallFunctionAsync_ShouldComplete_GivenACallerThatBlocksOnItsContext()
    {
        this.RespondWith(200, "42");
        BlockingCaller.Completes(() => this.client.CallFunctionAsync(Returning<long>()))
            .Should().BeTrue("a library call must not capture the caller's synchronization context");
    }

    [TestMethod]
    public void ExecuteFunctionAsync_ShouldComplete_GivenACallerThatBlocksOnItsContext()
    {
        this.RespondWith(200, string.Empty);
        BlockingCaller.Completes(() => this.client.ExecuteFunctionAsync(new VoidFunction("f", NoArguments.Value)))
            .Should().BeTrue("a library call must not capture the caller's synchronization context");
    }
}
