using System;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage;
using Supabase.Storage.Exceptions;
using Supabase.TestSupport;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Storage.Tests.RetryTransientFailures;

/// <summary>
///     How long the retry rule waits before each retry (storage.configuration.auto_retry): a random backoff of up to
///     500 ms doubling to a 20 second cap, or a usable <c>Retry-After</c> of at most 20 seconds, all on the supplied
///     clock. A cancellation during a wait ends the request.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class RetryBackoffTests
{
    private const int LimitSeconds = 20;
    private const int EnoughAttemptsToReachTheCap = 20;

    private static readonly TimeSpan[] BackoffBounds = [TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1)];

    private readonly FakeTimeProvider clock = new();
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
    public async Task ListBuckets_ShouldBackOffWithinTheDoublingBound_GivenNoRetryAfter()
    {
        await this.RunUntilExhausted(this.Client());
        using (new AssertionScope())
        {
            this.retries.Delays.Should().HaveCount(BackoffBounds.Length);
            for (var retry = 0; retry < BackoffBounds.Length; retry++)
                this.retries.Delays[retry].Should().BeGreaterThanOrEqualTo(TimeSpan.Zero).And.BeLessThanOrEqualTo(BackoffBounds[retry],
                    "the n-th retry waits a random duration from 0 to min(20 s, 500 ms x 2^(n-1))");
        }
    }

    [TestMethod]
    public async Task ListBuckets_ShouldJitterEachBackoff_GivenNoRetryAfter()
    {
        await this.RunUntilExhausted(this.Client());
        this.retries.Delays.Should().NotEqual(BackoffBounds,
            "the jitter is required: without it, every client that lost the same connection retries at the same instant");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldNeverWaitLongerThanTheCap_GivenManyAttempts()
    {
        var options = this.Options();
        options.MaxAttempts = EnoughAttemptsToReachTheCap;
        await this.RunUntilExhausted(new Client(this.server.Url!, options));
        this.retries.Delays.Should().HaveCount(EnoughAttemptsToReachTheCap - 1)
            .And.OnlyContain(delay => delay <= TimeSpan.FromSeconds(LimitSeconds), "no backoff exceeds 20 s");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldWaitExactlyTheRetryAfter_GivenTheLongestAllowed()
    {
        this.server.Given(Request.Create().UsingGet()).InScenario("retry").WillSetStateTo("retried")
            .RespondWith(Response.Create().WithStatusCode(503).WithHeader("Retry-After", $"{LimitSeconds}"));
        this.server.Given(Request.Create().UsingGet()).InScenario("retry").WhenStateIs("retried")
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("[]"));
        await this.retries.RunUntilCompleted(this.Client().ListBucketsAsync());
        this.retries.Delays.Should().Equal([TimeSpan.FromSeconds(LimitSeconds)], "a Retry-After from 1 s to 20 s is waited exactly, with no jitter");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldReturnTheAnswer_GivenARetryAfterOverTwentySeconds()
    {
        this.server.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(503).WithHeader("Retry-After", $"{LimitSeconds + 1}"));
        var act = () => this.retries.RunUntilCompleted(this.Client().ListBucketsAsync());
        await act.Should().ThrowAsync<SupabaseStorageException>();
        this.server.LogEntries.Should().ContainSingle("a shorter wait would spend an attempt on a request the service said would fail");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldStopRetrying_GivenCancellationDuringTheWait()
    {
        using var cancellation = new CancellationTokenSource();
        this.server.Given(Request.Create().UsingGet()).RespondWith(Response.Create().WithStatusCode(503));
        var list = this.Client().ListBucketsAsync(cancellation.Token);
        await this.retries.UntilScheduled(1);
        await cancellation.CancelAsync();
        var act = () => list;
        await act.Should().ThrowAsync<OperationCanceledException>();
        this.server.LogEntries.Should().ContainSingle("a cancelled request sends no further attempt");
    }

    private async Task RunUntilExhausted(Client client)
    {
        this.server.Given(Request.Create().UsingGet()).RespondWith(Response.Create().WithStatusCode(503));
        var act = () => this.retries.RunUntilCompleted(client.ListBucketsAsync());
        await act.Should().ThrowAsync<SupabaseStorageException>();
    }

    private Client Client() => new(this.server.Url!, this.Options());

    private ClientOptions Options() => new() { TimeProvider = this.clock, Logger = this.logs.Logger };
}
