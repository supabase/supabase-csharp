using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Core.Http;
using Supabase.TestSupport;

namespace Core.Tests.Http;

/// <summary>Covers <see cref="RetryExecutor"/>: retry/backoff policy, cancellation, and single-send behavior when disabled.</summary>
[TestClass]
[TestCategory("Unit")]
public class RetryExecutorTests
{
    private static readonly RetryOptions Fast = new() { MaxRetries = 2, BaseDelay = TimeSpan.FromMilliseconds(1), MaxDelay = TimeSpan.FromMilliseconds(5) };

    [TestMethod]
    [DataRow(HttpStatusCode.OK, true)]
    [DataRow(HttpStatusCode.ServiceUnavailable, false)]
    [DataRow(HttpStatusCode.NotFound, true)]
    public async Task SendAsync_ShouldSendOnce_GivenNoRetryNeeded(HttpStatusCode status, bool retriesEnabled)
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(status));
        using var client = new HttpClient(handler);
        var response = await RetryExecutor.SendAsync(client, Get, retriesEnabled ? Fast : new RetryOptions());
        response.StatusCode.Should().Be(status);
        handler.CallCount.Should().Be(1, "success, a non-retryable status, and disabled retries all send exactly once");
    }

    [TestMethod]
    public async Task SendAsync_ShouldRetryUntilSuccess_GivenRetryableStatusThenSuccess()
    {
        var responses = new Queue<HttpStatusCode>([HttpStatusCode.ServiceUnavailable, HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK]);
        var handler = new StubHandler(_ => new HttpResponseMessage(responses.Dequeue()));
        using var client = new HttpClient(handler);
        var response = await RetryExecutor.SendAsync(client, Get, Fast);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        handler.CallCount.Should().Be(3, "a fresh request per attempt is required — HttpRequestMessage can't be sent twice");
    }

    [TestMethod]
    public async Task SendAsync_ShouldReturnLastResponse_GivenRetriesExhausted()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        using var client = new HttpClient(handler);
        var response = await RetryExecutor.SendAsync(client, Get, Fast);
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        handler.CallCount.Should().Be(3, "the initial attempt plus MaxRetries retries");
    }

    [TestMethod]
    public async Task SendAsync_ShouldRetryTransportException_GivenTransientFailureThenSuccess()
    {
        var attempts = 0;
        var handler = new StubHandler(_ => ++attempts == 1 ? throw new HttpRequestException("connection reset") : new HttpResponseMessage(HttpStatusCode.OK));
        using var client = new HttpClient(handler);
        var response = await RetryExecutor.SendAsync(client, Get, Fast);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task SendAsync_ShouldRethrowTransportException_GivenRetriesExhausted()
    {
        var handler = new StubHandler(_ => throw new HttpRequestException("connection reset"));
        using var client = new HttpClient(handler);
        var act = () => RetryExecutor.SendAsync(client, Get, Fast);
        await act.Should().ThrowAsync<HttpRequestException>();
        handler.CallCount.Should().Be(3);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(2)]
    public async Task SendAsync_ShouldPreserveTheTransportStackTrace_GivenNoRetriesLeft(int maxRetries)
    {
        using var client = new HttpClient(new StubHandler(FailRequest));
        var act = () => RetryExecutor.SendAsync(client, Get, Fast with { MaxRetries = maxRetries });
        var failure = await act.Should().ThrowAsync<HttpRequestException>();
        failure.Which.StackTrace.Should().Contain(nameof(FailRequest));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static HttpResponseMessage FailRequest(HttpRequestMessage _) => throw new HttpRequestException("connection reset");

    [TestMethod]
    public async Task SendAsync_ShouldCapBackoffDelay_GivenDelayExceedsMaxDelay()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        using var client = new HttpClient(handler);
        var options = new RetryOptions { MaxRetries = 4, BaseDelay = TimeSpan.FromMilliseconds(20), MaxDelay = TimeSpan.FromMilliseconds(25), UseJitter = false };
        var stopwatch = Stopwatch.StartNew();
        await RetryExecutor.SendAsync(client, Get, options);
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromMilliseconds(250), "backoff should be capped at MaxDelay, not grow unbounded");
    }

    [TestMethod]
    public async Task SendAsync_ShouldStopRetrying_GivenCancellationDuringBackoffDelay()
    {
        using var cts = new CancellationTokenSource();
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        using var client = new HttpClient(handler);
        var options = new RetryOptions { MaxRetries = 5, BaseDelay = TimeSpan.FromSeconds(30), MaxDelay = TimeSpan.FromSeconds(30) };
        var act = () => RetryExecutor.SendAsync(client, Get, options, cts.Token);
        cts.CancelAfter(TimeSpan.FromMilliseconds(20));
        await act.Should().ThrowAsync<OperationCanceledException>();
        handler.CallCount.Should().Be(1, "cancellation fires during the first backoff delay, before a second attempt");
    }

    [TestMethod]
    public async Task SendAsync_ShouldRetry_GivenTheSuppliedClockReachedTheBackoff()
    {
        var clock = new FakeTimeProvider();
        var responses = new Queue<HttpStatusCode>([HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK]);
        var handler = new StubHandler(_ => new HttpResponseMessage(responses.Dequeue()));
        using var client = new HttpClient(handler);
        var send = RetryExecutor.SendAsync(client, Get, OneRetryAfter(TimeSpan.FromHours(1)), TracePropagation.Enabled, null, clock, CancellationToken.None);
        clock.Advance(TimeSpan.FromHours(1));
        (await send.WaitAsync(TimeSpan.FromSeconds(5))).StatusCode.Should().Be(HttpStatusCode.OK, "an hour on the supplied clock is the whole backoff, however little real time passed");
    }

    [TestMethod]
    public void SendAsync_ShouldNotRetryYet_GivenTheSuppliedClockIsShortOfTheBackoff()
    {
        var clock = new FakeTimeProvider();
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        using var client = new HttpClient(handler);
        _ = RetryExecutor.SendAsync(client, Get, OneRetryAfter(TimeSpan.FromHours(1)), TracePropagation.Enabled, null, clock, CancellationToken.None);
        clock.Advance(TimeSpan.FromHours(1) - TimeSpan.FromTicks(1));
        handler.CallCount.Should().Be(1, "the retry waits the full backoff on the supplied clock");
    }

    [TestMethod]
    public async Task SendAsync_ShouldCountEachRetryInAHeader_GivenARuleThatCountsRetries()
    {
        var sent = new List<string?>();
        var handler = new StubHandler(request =>
        {
            sent.Add(request.Headers.TryGetValues("X-Retry-Count", out var values) ? string.Join(",", values) : null);
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        });
        using var client = new HttpClient(handler);
        await SendWith(client, CountingRule);
        sent.Should().Equal([null, "1", "2"], "the n-th retry carries X-Retry-Count: n and the first attempt none");
    }

    [TestMethod]
    public async Task SendAsync_ShouldNotCountRetries_GivenACallersPolicy()
    {
        var sent = new List<bool>();
        var handler = new StubHandler(request =>
        {
            sent.Add(request.Headers.Contains("X-Retry-Count"));
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        });
        using var client = new HttpClient(handler);
        await RetryExecutor.SendAsync(client, Get, Fast);
        sent.Should().OnlyContain(counted => !counted, "only a rule that counts retries adds the header");
    }

    [TestMethod]
    public async Task SendAsync_ShouldRetryATimedOutAttempt_GivenARuleThatRetriesThem()
    {
        var attempts = 0;
        var handler = new StubHandler(_ => ++attempts == 1 ? throw new TaskCanceledException("HttpClient.Timeout elapsed") : new HttpResponseMessage(HttpStatusCode.OK));
        using var client = new HttpClient(handler);
        (await SendWith(client, CountingRule)).StatusCode.Should().Be(HttpStatusCode.OK, "an attempt the HTTP client timed out is transient");
    }

    [TestMethod]
    public async Task SendAsync_ShouldRethrowTheTimeout_GivenTimedOutAttemptsExhaustTheRule()
    {
        var handler = new StubHandler(_ => throw new TaskCanceledException("HttpClient.Timeout elapsed"));
        using var client = new HttpClient(handler);
        var act = () => SendWith(client, CountingRule);
        await act.Should().ThrowAsync<TaskCanceledException>();
        handler.CallCount.Should().Be(CountingRule.MaxRetries + 1);
    }

    [TestMethod]
    public async Task SendAsync_ShouldNotRetryATimedOutAttempt_GivenACallersPolicy()
    {
        var handler = new StubHandler(_ => throw new TaskCanceledException("HttpClient.Timeout elapsed"));
        using var client = new HttpClient(handler);
        var act = () => RetryExecutor.SendAsync(client, Get, Fast);
        await act.Should().ThrowAsync<TaskCanceledException>();
        handler.CallCount.Should().Be(1, "a caller's policy retries transport failures only, as before");
    }

    [TestMethod]
    public async Task SendAsync_ShouldNotRetry_GivenTheCallerCancelledTheAttempt()
    {
        using var cancellation = new CancellationTokenSource();
        var handler = new StubHandler(_ =>
        {
            cancellation.Cancel();
            throw new TaskCanceledException();
        });
        using var client = new HttpClient(handler);
        var act = () => RetryExecutor.SendAsync(client, Get, CountingRule, TracePropagation.Enabled, null, new FakeTimeProvider(), HttpCompletionOption.ResponseContentRead, cancellation.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
        handler.CallCount.Should().Be(1, "a cancellation is surfaced at once, never retried");
    }

    [TestMethod]
    public void SendAsync_ShouldCompleteARetry_GivenTheAttemptCompletedOnTheCallersBlockedContext()
    {
        var responses = new Queue<HttpStatusCode>([HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK]);
        using var client = new HttpClient(new StubHandler(_ => new HttpResponseMessage(responses.Dequeue())));
        var rule = CountingRule with { BaseDelay = TimeSpan.FromMilliseconds(1), MaxDelay = TimeSpan.FromMilliseconds(1) };
        BlockingCaller.Completes(() => SendWith(client, rule))
            .Should().BeTrue("the backoff never resumes on the caller's synchronization context, even when the attempt completed on it");
    }

    [TestMethod]
    public async Task SendAsync_ShouldSendAgain_GivenTheRenewalRenewsAfterUnauthorized()
    {
        var handler = new StubHandler(StatusesInTurn(HttpStatusCode.Unauthorized, HttpStatusCode.OK));
        using var client = new HttpClient(handler);
        var response = await SendRenewing(client, CountingRule, Renewing(true));
        response.StatusCode.Should().Be(HttpStatusCode.OK, "a renewed credential is sent again after a 401 (RFC 6750, section 3.1)");
    }

    [TestMethod]
    public async Task SendAsync_ShouldReturnTheUnauthorizedResponse_GivenTheRenewalDeclines()
    {
        var handler = new StubHandler(StatusesInTurn(HttpStatusCode.Unauthorized, HttpStatusCode.OK));
        using var client = new HttpClient(handler);
        var response = await SendRenewing(client, CountingRule, Renewing(false));
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "a renewal that declines leaves the server's 401 as the outcome");
    }

    [TestMethod]
    public async Task SendAsync_ShouldStopAtTheRenewalLimit_GivenTheRuleAllowsMoreRetries()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        using var client = new HttpClient(handler);
        await SendRenewing(client, CountingRule with { MaxRetries = MaxRenewals + 2 }, Renewing(true));
        handler.CallCount.Should().Be(MaxRenewals + 1, "renewal re-sends of one request are capped at a small fixed count");
    }

    [TestMethod]
    public async Task SendAsync_ShouldStopAtTheRuleLimit_GivenTheRenewalAllowsMoreRetries()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        using var client = new HttpClient(handler);
        await SendRenewing(client, CountingRule with { MaxRetries = 1 }, Renewing(true));
        handler.CallCount.Should().Be(2, "a renewal spends a retry of the request's own rule");
    }

    [TestMethod]
    public async Task SendAsync_ShouldNotRenew_GivenRetriesAreDisabled()
    {
        var handler = new StubHandler(StatusesInTurn(HttpStatusCode.Unauthorized, HttpStatusCode.OK));
        using var client = new HttpClient(handler);
        await SendRenewing(client, RetryRule.None, Renewing(true));
        handler.CallCount.Should().Be(1, "a request whose rule allows no retry is sent once");
    }

    [TestMethod]
    public async Task SendAsync_ShouldShareTheRetries_GivenATransientFailureBeforeUnauthorized()
    {
        var handler = new StubHandler(StatusesInTurn(HttpStatusCode.ServiceUnavailable, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.OK));
        using var client = new HttpClient(handler);
        var response = await SendRenewing(client, CountingRule with { BaseDelay = TimeSpan.FromMilliseconds(1), MaxDelay = TimeSpan.FromMilliseconds(1) }, Renewing(true));
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "a transient retry and a renewal spend the same two retries, so the third attempt is the last");
    }

    [TestMethod]
    public async Task SendAsync_ShouldNotRenew_GivenAnotherStatus()
    {
        var renewals = 0;
        using var client = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)));
        await SendRenewing(client, CountingRule, new CredentialRenewal(MaxRenewals, _ => Task.FromResult(++renewals > 0)));
        renewals.Should().Be(0, "only a 401 says that the credential was rejected");
    }

    [TestMethod]
    public async Task SendAsync_ShouldRenew_GivenAMethodTheRuleDoesNotRetry()
    {
        var handler = new StubHandler(StatusesInTurn(HttpStatusCode.Unauthorized, HttpStatusCode.OK));
        using var client = new HttpClient(handler);
        var response = await RetryExecutor.SendAsync(client, () => new HttpRequestMessage(HttpMethod.Post, "http://localhost/"),
            CountingRule with { RetryableMethods = new HashSet<HttpMethod> { HttpMethod.Get } }, Renewing(true), TracePropagation.Enabled, null, TimeProvider.System,
            HttpCompletionOption.ResponseContentRead, CancellationToken.None);
        response.StatusCode.Should().Be(HttpStatusCode.OK, "the server rejects the credential before running the request, so a write is safe to send again");
    }

    [TestMethod]
    public async Task SendAsync_ShouldPropagateTheRenewalFailure()
    {
        using var client = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)));
        var act = () => SendRenewing(client, CountingRule, new CredentialRenewal(MaxRenewals, _ => throw new InvalidOperationException("no session")));
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("no session");
    }

    [TestMethod]
    public async Task SendAsync_ShouldCountTheRenewedSend()
    {
        var retryCounts = new List<string?>();
        var respond = StatusesInTurn(HttpStatusCode.Unauthorized, HttpStatusCode.OK);
        using var client = new HttpClient(new StubHandler(request =>
        {
            retryCounts.Add(request.Headers.TryGetValues("X-Retry-Count", out var values) ? string.Join(",", values) : null);
            return respond(request);
        }));
        await SendRenewing(client, CountingRule, Renewing(true));
        retryCounts.Should().Equal([null, "1"], "a renewed send is a retry of the request");
    }

    [TestMethod]
    public async Task SendAsync_ShouldSendTheRenewedRequestWithoutWaiting()
    {
        using var client = new HttpClient(new StubHandler(StatusesInTurn(HttpStatusCode.Unauthorized, HttpStatusCode.OK)));
        var send = () => RetryExecutor.SendAsync(client, Get, CountingRule with { BaseDelay = TimeSpan.FromHours(1), MaxDelay = TimeSpan.FromHours(1) }, Renewing(true),
            TracePropagation.Enabled, null, new FakeTimeProvider(), HttpCompletionOption.ResponseContentRead, CancellationToken.None);
        (await send.Should().CompleteWithinAsync(TimeSpan.FromSeconds(5), "a renewed credential has nothing to wait for, so no backoff precedes it"))
            .Which.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task SendAsync_ShouldPassTheCancellationTokenToTheRenewal()
    {
        using var cancellation = new CancellationTokenSource();
        var received = CancellationToken.None;
        using var client = new HttpClient(new StubHandler(StatusesInTurn(HttpStatusCode.Unauthorized, HttpStatusCode.OK)));
        await RetryExecutor.SendAsync(client, Get, CountingRule, new CredentialRenewal(MaxRenewals, token => Task.FromResult((received = token) == token)),
            TracePropagation.Enabled, null, TimeProvider.System, HttpCompletionOption.ResponseContentRead, cancellation.Token);
        received.Should().Be(cancellation.Token);
    }

    [TestMethod]
    public void SendAsync_ShouldCompleteARenewal_GivenTheCallersContextIsBlocked()
    {
        using var client = new HttpClient(new StubHandler(StatusesInTurn(HttpStatusCode.Unauthorized, HttpStatusCode.OK)));
        var renewal = new CredentialRenewal(MaxRenewals, async cancellationToken =>
        {
            await Task.Delay(TimeSpan.FromMilliseconds(1), cancellationToken).ConfigureAwait(false);
            return true;
        });
        BlockingCaller.Completes(() => SendRenewing(client, CountingRule, renewal))
            .Should().BeTrue("the renewal never resumes on the caller's synchronization context");
    }

    [TestMethod]
    public async Task SendAsync_ShouldReleaseTheRejectedResponse_GivenTheRequestIsSentAgain()
    {
        var rejected = new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("rejected") };
        var responses = new Queue<HttpResponseMessage>([rejected, new HttpResponseMessage(HttpStatusCode.OK)]);
        using var client = new HttpClient(new StubHandler(_ => responses.Dequeue()));
        await SendRenewing(client, CountingRule, Renewing(true));
        var read = () => rejected.Content.ReadAsStringAsync();
        await read.Should().ThrowAsync<ObjectDisposedException>("a response that a later attempt replaced is disposed");
    }

    [TestMethod]
    public async Task SendAsync_ShouldReleaseTheRejectedResponse_GivenTheRenewalFails()
    {
        var rejected = new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("rejected") };
        using var client = new HttpClient(new StubHandler(_ => rejected));
        var send = () => SendRenewing(client, CountingRule, new CredentialRenewal(MaxRenewals, _ => throw new InvalidOperationException("no session")));
        await send.Should().ThrowAsync<InvalidOperationException>();
        var read = () => rejected.Content.ReadAsStringAsync();
        await read.Should().ThrowAsync<ObjectDisposedException>("the caller never receives a response it would have to dispose");
    }

    private const int MaxRenewals = 3;

    private static CredentialRenewal Renewing(bool renews) => new(MaxRenewals, _ => Task.FromResult(renews));

    private static Func<HttpRequestMessage, HttpResponseMessage> StatusesInTurn(params HttpStatusCode[] statuses)
    {
        var remaining = new Queue<HttpStatusCode>(statuses);
        return _ => new HttpResponseMessage(remaining.Dequeue());
    }

    private static Task<HttpResponseMessage> SendRenewing(HttpClient client, RetryRule rule, CredentialRenewal renewal) =>
        RetryExecutor.SendAsync(client, Get, rule, renewal, TracePropagation.Enabled, null, TimeProvider.System, HttpCompletionOption.ResponseContentRead, CancellationToken.None);

    private static readonly RetryRule CountingRule = new()
    {
        MaxRetries = 2,
        RetryableStatusCodes = new HashSet<int> { 503 },
        CountsRetries = true,
        RetriesTimedOutAttempts = true
    };

    private static Task<HttpResponseMessage> SendWith(HttpClient client, RetryRule rule) =>
        RetryExecutor.SendAsync(client, Get, rule, TracePropagation.Enabled, null, TimeProvider.System, HttpCompletionOption.ResponseContentRead, CancellationToken.None);

    private static RetryOptions OneRetryAfter(TimeSpan backoff) => new() { MaxRetries = 1, BaseDelay = backoff, MaxDelay = backoff, UseJitter = false };

    private static HttpRequestMessage Get() => new(HttpMethod.Get, "http://localhost/");

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.CallCount++;
            return Task.FromResult(respond(request));
        }
    }
}
