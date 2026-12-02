using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.RetryTransientFailures;
using Supabase.TestSupport;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Postgrest.Tests.AccessToken;

/// <summary>
///     How a request renews an access token PostgREST rejects with <c>401</c> (database.configuration.access_token,
///     Renewal): a token from a callback is asked for again and the request sent again at once, any method, as a retry
///     that spends the request's retries; a fixed token, a request sent without a token, a null renewal, a failing
///     callback and disabled retries all end with the 401 or the callback's failure.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class RenewAccessTokenRequestTests
{
    private const string RejectedToken = "rejected-token";
    private const string RenewedToken = "renewed-token";
    private const int MaxAttempts = 4;
    private const string Unauthorized = """{"code":"PGRST301","details":null,"hint":null,"message":"JWSError JWSInvalidSignature"}""";

    private readonly FakeTimeProvider clock = new();
    private readonly LogCapture logs = new();
    private WireMockServer server = null!;
    private ScheduledRetries retries = null!;
    private Func<CancellationToken, Task<string?>> retrieveAccessToken = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.server.Given(Request.Create().UsingAnyMethod()).AtPriority(10)
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("[]"));
        this.server.Given(Request.Create().UsingAnyMethod().WithHeader("Authorization", $"Bearer {RejectedToken}")).AtPriority(1)
            .RespondWith(Response.Create().WithStatusCode(401).WithHeader("Content-Type", "application/json").WithBody(Unauthorized));
        this.retries = new ScheduledRetries(this.clock, this.logs);
        this.retrieveAccessToken = Substitute.For<Func<CancellationToken, Task<string?>>>();
        this.retrieveAccessToken(Arg.Any<CancellationToken>()).Returns(RejectedToken, RenewedToken);
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    public async Task Get_ShouldSendTheRenewedToken_GivenTheTokenIsRejected()
    {
        await this.ClientWithCallback().Table<Todo>().Get();
        this.Authorizations().Should().Equal([$"Bearer {RejectedToken}", $"Bearer {RenewedToken}"], "a 401 asks the callback for a new token and sends the request again (RFC 6750, section 3.1)");
    }

    [TestMethod]
    public async Task Insert_ShouldSendTheRenewedToken_GivenTheTokenIsRejected()
    {
        await this.ClientWithCallback().Table<Todo>().Insert(new Todo { Name = "walk the dog" });
        this.Authorizations().Should().Equal([$"Bearer {RejectedToken}", $"Bearer {RenewedToken}"], "PostgREST rejects the token before running the write, so it is safe to send again");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheRenewedToken_GivenTheCallbackIsAClientOption()
    {
        await new Client(this.server.Url!, this.Options(this.retrieveAccessToken)).Table<Todo>().Get();
        this.Authorizations().Last().Should().Be($"Bearer {RenewedToken}", "the umbrella client's third-party callback reaches the database client through this option");
    }

    [TestMethod]
    public async Task Get_ShouldCountTheRenewedSendAsARetry()
    {
        await this.ClientWithCallback().Table<Todo>().Get();
        this.server.LogEntries.Select(entry => entry.RequestMessage!.Headers!.TryGetValue("X-Retry-Count", out var count) ? count.Single() : null)
            .Should().Equal([null, "1"], "a renewed send is a retry of the request");
    }

    [TestMethod]
    public async Task Get_ShouldThrowTheLastUnauthorized_GivenEveryTokenIsRejected()
    {
        this.retrieveAccessToken(Arg.Any<CancellationToken>()).Returns(RejectedToken);
        var act = () => this.ClientWithCallback().Table<Todo>().Get();
        (await act.Should().ThrowAsync<PostgrestException>()).Which.Reason.Should().Be(FailureHint.Reason.NotAuthorized);
        this.server.LogEntries.Should().HaveCount(MaxAttempts, "renewal shares the request's three retries, so it cannot loop");
    }

    [TestMethod]
    public async Task Get_ShouldShareTheRetries_GivenTransientFailuresBeforeTheRejection()
    {
        this.server.Given(Request.Create().UsingGet()).InScenario("unavailable").WillSetStateTo("once").AtPriority(0)
            .RespondWith(Response.Create().WithStatusCode(503));
        this.server.Given(Request.Create().UsingGet()).InScenario("unavailable").WhenStateIs("once").WillSetStateTo("twice").AtPriority(0)
            .RespondWith(Response.Create().WithStatusCode(503));
        this.retrieveAccessToken(Arg.Any<CancellationToken>()).Returns(RejectedToken);
        var get = this.ClientWithCallback().Table<Todo>().Get();
        var act = () => this.retries.RunUntilCompleted(get);
        await act.Should().ThrowAsync<PostgrestException>();
        this.server.LogEntries.Should().HaveCount(MaxAttempts, "two transient retries and a renewal spend the same three retries");
    }

    [TestMethod]
    public async Task Get_ShouldNotRenew_GivenAFixedToken()
    {
        var act = () => new Client(this.server.Url!, this.Options()).WithAccessToken(RejectedToken).Table<Todo>().Get();
        await act.Should().ThrowAsync<PostgrestException>();
        this.server.LogEntries.Should().ContainSingle("only a token from a callback can be renewed");
    }

    [TestMethod]
    public async Task Get_ShouldNotRenew_GivenTheCallbackSuppliedNoToken()
    {
        this.retrieveAccessToken(Arg.Any<CancellationToken>()).Returns((string?) null, RenewedToken);
        var client = this.ClientWithCallback();
        client.Options.Headers["Authorization"] = $"Bearer {RejectedToken}";
        var act = () => client.Table<Todo>().Get();
        await act.Should().ThrowAsync<PostgrestException>();
        this.server.LogEntries.Should().ContainSingle("the rejected credential was the client's own, not a token from the callback");
    }

    [TestMethod]
    public async Task Get_ShouldThrowTheUnauthorized_GivenTheCallbackSuppliesNoTokenOnRenewal()
    {
        this.retrieveAccessToken(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult<string?>(RejectedToken), _ => Task.FromResult<string?>(null));
        var act = () => this.ClientWithCallback().Table<Todo>().Get();
        (await act.Should().ThrowAsync<PostgrestException>()).Which.StatusCode.Should().Be(401);
        this.server.LogEntries.Should().ContainSingle("without a new token the request is not sent again with a lower-privilege credential");
    }

    [TestMethod]
    public async Task Get_ShouldThrowTheCallbacksFailure_GivenItFailsOnRenewal()
    {
        this.retrieveAccessToken(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult<string?>(RejectedToken), _ => throw new InvalidOperationException("no session"));
        var act = () => this.ClientWithCallback().Table<Todo>().Get();
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("no session");
        this.server.LogEntries.Should().ContainSingle("a failing callback fails the request");
    }

    [TestMethod]
    public async Task Get_ShouldNotRenew_GivenRetriesAreDisabled()
    {
        var act = () => this.ClientWithCallback().Table<Todo>().Retry(AutoRetry.Disabled).Get();
        await act.Should().ThrowAsync<PostgrestException>();
        this.server.LogEntries.Should().ContainSingle("a request with retries disabled is sent once");
    }

    private IPostgrestClient ClientWithCallback() =>
        new Client(this.server.Url!, this.Options()).WithAccessToken(this.retrieveAccessToken);

    private ClientOptions Options(Func<CancellationToken, Task<string?>>? callback = null) =>
        new() { TimeProvider = this.clock, Logger = this.logs.Logger, RetrieveAccessToken = callback };

    private string[] Authorizations() =>
        this.server.LogEntries.Select(entry => entry.RequestMessage!.Headers!["Authorization"].Single()).ToArray();
}
