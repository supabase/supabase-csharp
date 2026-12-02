using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using Supabase.TestSupport;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Postgrest.Tests.RetryTransientFailures;

/// <summary>
///     How long the default retry rule waits before each retry (database.configuration.auto_retry): a random backoff
///     of up to 1, 2 and 4 seconds, or a usable <c>Retry-After</c> of at most 30 seconds, all on the supplied clock.
///     A cancellation or the whole-request timeout during a wait ends the request.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class RetryBackoffTests
{
    private const int RetryAfterLimitSeconds = 30;

    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan[] BackoffBounds = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)];

    private readonly FakeTimeProvider clock = new(Now);
    private readonly LogCapture logs = new();
    private WireMockServer server = null!;
    private ScheduledRetries retries = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.retries = new ScheduledRetries(this.clock, this.logs);
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    public async Task Get_ShouldBackOffWithinTheDoublingBound_GivenNoRetryAfter()
    {
        await this.RunUntilExhausted(Response.Create().WithStatusCode(503));
        using (new AssertionScope())
        {
            this.retries.Delays.Should().HaveCount(BackoffBounds.Length);
            for (var retry = 0; retry < BackoffBounds.Length; retry++)
                this.retries.Delays[retry].Should().BeGreaterThanOrEqualTo(TimeSpan.Zero).And.BeLessThanOrEqualTo(BackoffBounds[retry],
                    "the n-th retry waits a random duration from 0 to min(30 s, 1 s x 2^(n-1))");
        }
    }

    [TestMethod]
    public async Task Get_ShouldJitterEachBackoff_GivenNoRetryAfter()
    {
        await this.RunUntilExhausted(Response.Create().WithStatusCode(503));
        this.retries.Delays.Should().NotEqual(BackoffBounds,
            "the jitter is required: without it, every client that lost the same connection retries at the same instant");
    }

    [TestMethod]
    public async Task Get_ShouldWaitExactlyTheRetryAfter_GivenDeltaSeconds()
    {
        this.RespondUnavailableThenRows(Response.Create().WithStatusCode(503).WithHeader("Retry-After", "2"));
        await this.retries.RunUntilCompleted(this.Client().Table<Todo>().Get());
        this.retries.Delays.Should().Equal([TimeSpan.FromSeconds(2)], "a Retry-After from 1 s to 30 s is waited exactly, with no jitter");
    }

    [TestMethod]
    public async Task Get_ShouldWaitUntilTheRetryAfter_GivenAnHttpDate()
    {
        var retryAt = Now.AddSeconds(5).ToString("r", CultureInfo.InvariantCulture);
        this.RespondUnavailableThenRows(Response.Create().WithStatusCode(503).WithHeader("Retry-After", retryAt));
        await this.retries.RunUntilCompleted(this.Client().Table<Todo>().Get());
        this.retries.Delays.Should().Equal([TimeSpan.FromSeconds(5)], "an HTTP-date is read against the supplied clock (RFC 9110, section 10.2.3)");
    }

    [TestMethod]
    public async Task Get_ShouldWaitTheLongestRetryAfter_GivenThirtySeconds()
    {
        this.RespondUnavailableThenRows(Response.Create().WithStatusCode(503).WithHeader("Retry-After", $"{RetryAfterLimitSeconds}"));
        await this.retries.RunUntilCompleted(this.Client().Table<Todo>().Get());
        this.retries.Delays.Should().Equal([TimeSpan.FromSeconds(RetryAfterLimitSeconds)], "30 s is the longest wait the spec allows");
    }

    [TestMethod]
    public async Task Get_ShouldReturnTheAnswer_GivenARetryAfterOverThirtySeconds()
    {
        this.server.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(503).WithHeader("Retry-After", $"{RetryAfterLimitSeconds + 1}"));
        var act = () => this.Client().Table<Todo>().Get();
        await act.Should().ThrowAsync<PostgrestException>();
        this.server.LogEntries.Should().ContainSingle("a shorter wait would spend an attempt on a request the server said would fail");
    }

    [TestMethod]
    [DataRow("0")]
    [DataRow("soon")]
    [DataRow("Tue, 01 Dec 2026 08:59:00 GMT")]
    public async Task Get_ShouldBackOffWithJitter_GivenAnUnusableRetryAfter(string retryAfter)
    {
        this.RespondUnavailableThenRows(Response.Create().WithStatusCode(503).WithHeader("Retry-After", retryAfter));
        await this.retries.RunUntilCompleted(this.Client().Table<Todo>().Get());
        this.retries.Delays.Should().ContainSingle().Which.Should().BeLessThanOrEqualTo(BackoffBounds[0],
            "zero, a past date or an unparsable value carries no usable time, so the jittered backoff applies");
    }

    [TestMethod]
    public async Task Get_ShouldStopRetrying_GivenCancellationDuringTheWait()
    {
        using var cancellation = new CancellationTokenSource();
        this.server.Given(Request.Create().UsingGet()).RespondWith(Response.Create().WithStatusCode(503));
        var get = this.Client().Table<Todo>().Get(cancellation.Token);
        await this.retries.UntilScheduled(1);
        await cancellation.CancelAsync();
        var act = () => get;
        await act.Should().ThrowAsync<OperationCanceledException>();
        this.server.LogEntries.Should().ContainSingle("a cancelled request sends no further attempt");
    }

    [TestMethod]
    public async Task Get_ShouldTimeOut_GivenTheRequestTimeoutEndsTheWait()
    {
        this.server.Given(Request.Create().UsingGet()).RespondWith(Response.Create().WithStatusCode(503).WithHeader("Retry-After", "20"));
        var options = this.Options();
        options.Timeout = TimeSpan.FromSeconds(10);
        var get = new Client(this.server.Url!, options).Table<Todo>().Get();
        await this.retries.UntilScheduled(1);
        this.clock.Advance(TimeSpan.FromSeconds(10));
        var act = () => get;
        (await act.Should().ThrowAsync<TaskCanceledException>()).Which.InnerException.Should().BeOfType<TimeoutException>(
            "a timeout the caller set for the whole request is a cancellation, not the timeout of a single attempt");
        this.server.LogEntries.Should().ContainSingle();
    }

    private async Task RunUntilExhausted(IResponseBuilder unavailable)
    {
        this.server.Given(Request.Create().UsingGet()).RespondWith(unavailable);
        var act = () => this.retries.RunUntilCompleted(this.Client().Table<Todo>().Get());
        await act.Should().ThrowAsync<PostgrestException>();
    }

    private void RespondUnavailableThenRows(IResponseBuilder unavailable)
    {
        this.server.Given(Request.Create().UsingGet()).InScenario("retry").WillSetStateTo("retried").RespondWith(unavailable);
        this.server.Given(Request.Create().UsingGet()).InScenario("retry").WhenStateIs("retried")
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("[]"));
    }

    private Client Client() => new(this.server.Url!, this.Options());

    private ClientOptions Options() => new() { TimeProvider = this.clock, Logger = this.logs.Logger };
}
