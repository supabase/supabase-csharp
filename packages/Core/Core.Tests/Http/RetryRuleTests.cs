using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Core.Http;

namespace Core.Tests.Http;

/// <summary>
///     Covers <see cref="RetryRule" />: which failed attempts it sends again (methods, statuses, attempt limit) and the
///     wait before each retry (doubling backoff, its cap, jitter, and a <c>Retry-After</c> in delta-seconds or HTTP-date form).
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class RetryRuleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan BaseDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan RetryAfterLimit = TimeSpan.FromSeconds(30);

    private static readonly RetryRule Reads = new()
    {
        MaxRetries = 3,
        BaseDelay = BaseDelay,
        MaxDelay = MaxDelay,
        RetryableStatusCodes = new HashSet<int> { 503 },
        RetryableMethods = new HashSet<HttpMethod> { HttpMethod.Get },
        RetryAfterLimit = RetryAfterLimit
    };

    private static readonly RetryRule RateLimited = Reads with
    {
        RetryableStatusCodes = new HashSet<int> { 429, 503 },
        StatusCodesNeedingRetryAfter = new HashSet<int> { 429 }
    };

    private readonly FakeTimeProvider clock = new(Now);

    [TestMethod]
    [DataRow(0, 1000)]
    [DataRow(1, 2000)]
    [DataRow(2, 3000)]
    public void DelayBeforeRetry_ShouldDoubleTheBackoffUpToTheCap_GivenNoJitter(int retriesSoFar, int expectedMs) =>
        Reads.DelayBeforeRetry(HttpMethod.Get, Unavailable(), retriesSoFar, this.clock)
            .Should().Be(TimeSpan.FromMilliseconds(expectedMs), "the n-th retry waits min(cap, base x 2^(n-1))");

    [TestMethod]
    public void DelayBeforeRetry_ShouldEndTheRetries_GivenTheAttemptLimitReached() =>
        Reads.DelayBeforeRetry(HttpMethod.Get, Unavailable(), Reads.MaxRetries, this.clock).Should().BeNull();

    [TestMethod]
    public void DelayBeforeRetry_ShouldEndTheRetries_GivenAMethodTheRuleDoesNotPermit() =>
        Reads.DelayBeforeRetry(HttpMethod.Post, Unavailable(), 0, this.clock).Should().BeNull("only the methods the rule names are sent twice");

    [TestMethod]
    public void DelayBeforeRetry_ShouldRetryEveryMethod_GivenTheRuleNamesNone() =>
        (Reads with { RetryableMethods = null }).DelayBeforeRetry(HttpMethod.Post, Unavailable(), 0, this.clock).Should().NotBeNull();

    [TestMethod]
    public void DelayBeforeRetry_ShouldEndTheRetries_GivenANonTransientStatus() =>
        Reads.DelayBeforeRetry(HttpMethod.Get, new HttpResponseMessage(HttpStatusCode.InternalServerError), 0, this.clock).Should().BeNull();

    [TestMethod]
    public void DelayBeforeRetry_ShouldBackOff_GivenAFailureWithoutResponse() =>
        Reads.DelayBeforeRetry(HttpMethod.Get, null, 0, this.clock).Should().Be(BaseDelay, "a network failure is transient and carries no Retry-After");

    [TestMethod]
    public void DelayBeforeRetry_ShouldWaitTheRetryAfter_GivenDeltaSeconds() =>
        Reads.DelayBeforeRetry(HttpMethod.Get, Unavailable(retryAfter: "7"), 0, this.clock).Should().Be(TimeSpan.FromSeconds(7));

    [TestMethod]
    public void DelayBeforeRetry_ShouldWaitUntilTheRetryAfter_GivenAnHttpDate() =>
        Reads.DelayBeforeRetry(HttpMethod.Get, Unavailable(retryAfter: Now.AddSeconds(12).ToString("r", CultureInfo.InvariantCulture)), 0, this.clock)
            .Should().Be(TimeSpan.FromSeconds(12), "an HTTP-date is measured against the supplied clock");

    [TestMethod]
    public void DelayBeforeRetry_ShouldWaitTheRetryAfter_GivenTheLimit() =>
        Reads.DelayBeforeRetry(HttpMethod.Get, Unavailable(retryAfter: "30"), 0, this.clock).Should().Be(RetryAfterLimit);

    [TestMethod]
    public void DelayBeforeRetry_ShouldEndTheRetries_GivenARetryAfterOverTheLimit() =>
        Reads.DelayBeforeRetry(HttpMethod.Get, Unavailable(retryAfter: "31"), 0, this.clock).Should().BeNull("the server said a retry would fail for longer than the rule waits");

    [TestMethod]
    [DataRow("0")]
    [DataRow("soon")]
    [DataRow("Tue, 01 Dec 2026 08:59:00 GMT")]
    public void DelayBeforeRetry_ShouldBackOff_GivenAnUnusableRetryAfter(string retryAfter) =>
        Reads.DelayBeforeRetry(HttpMethod.Get, Unavailable(retryAfter), 0, this.clock).Should().Be(BaseDelay, "a value with no usable time leaves the backoff in place");

    [TestMethod]
    public void DelayBeforeRetry_ShouldWaitTheRetryAfter_GivenAStatusThatNeedsOne() =>
        RateLimited.DelayBeforeRetry(HttpMethod.Get, TooManyRequests(retryAfter: "7"), 0, this.clock).Should().Be(TimeSpan.FromSeconds(7));

    [TestMethod]
    [DataRow(null)]
    [DataRow("0")]
    public void DelayBeforeRetry_ShouldEndTheRetries_GivenAStatusThatNeedsARetryAfterWithoutAUsableOne(string? retryAfter) =>
        RateLimited.DelayBeforeRetry(HttpMethod.Get, TooManyRequests(retryAfter), 0, this.clock).Should().BeNull("without a Retry-After there is no safe time to come back");

    [TestMethod]
    public void DelayBeforeRetry_ShouldBackOff_GivenAFailureWithoutResponseAndAStatusThatNeedsARetryAfter() =>
        RateLimited.DelayBeforeRetry(HttpMethod.Get, null, 0, this.clock).Should().Be(BaseDelay, "a network failure has no status to wait on");

    [TestMethod]
    public void DelayBeforeRetry_ShouldIgnoreTheRetryAfter_GivenARuleWithoutALimit() =>
        (Reads with { RetryAfterLimit = null }).DelayBeforeRetry(HttpMethod.Get, Unavailable(retryAfter: "7"), 0, this.clock).Should().Be(BaseDelay);

    [TestMethod]
    public void DelayBeforeRetry_ShouldStayWithinTheBackoff_GivenJitter()
    {
        var jittered = Reads with { UseJitter = true };
        var delays = new List<TimeSpan>();
        for (var draw = 0; draw < 20; draw++)
            delays.Add(jittered.DelayBeforeRetry(HttpMethod.Get, Unavailable(), 0, this.clock)!.Value);
        delays.Should().OnlyContain(delay => delay >= TimeSpan.Zero && delay <= BaseDelay).And.Contain(delay => delay < BaseDelay,
            "each wait is a fresh random duration from zero to the backoff");
    }

    [TestMethod]
    public void Of_ShouldKeepTheCallersPolicy()
    {
        var options = new RetryOptions { MaxRetries = 2, BaseDelay = BaseDelay, MaxDelay = MaxDelay, UseJitter = false, RetryableStatusCodes = new HashSet<int> { 429 } };
        RetryRule.Of(options).Should().Be(new RetryRule
        {
            MaxRetries = 2, BaseDelay = BaseDelay, MaxDelay = MaxDelay, UseJitter = false, RetryableStatusCodes = options.RetryableStatusCodes
        }, "a caller's policy retries every method, ignores Retry-After and adds no header");
    }

    private static HttpResponseMessage Unavailable(string? retryAfter = null) => Failed(HttpStatusCode.ServiceUnavailable, retryAfter);

    private static HttpResponseMessage TooManyRequests(string? retryAfter) => Failed(HttpStatusCode.TooManyRequests, retryAfter);

    private static HttpResponseMessage Failed(HttpStatusCode status, string? retryAfter)
    {
        var response = new HttpResponseMessage(status);
        if (retryAfter != null)
            response.Headers.TryAddWithoutValidation("Retry-After", retryAfter);
        return response;
    }
}
