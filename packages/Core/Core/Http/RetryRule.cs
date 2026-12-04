using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;

namespace Supabase.Core.Http;

/// <summary>
/// Which failed attempts <see cref="RetryExecutor"/> sends again and how long it waits before each retry.
/// A product with a fixed retry rule declares it here; <see cref="Of"/> keeps a caller's <see cref="RetryOptions"/> as they are.
/// </summary>
internal sealed record RetryRule
{
    private static readonly ThreadLocal<Random> RandomProvider = new(() => new Random(Guid.NewGuid().GetHashCode()));

    /// <summary>Sends every request once.</summary>
    internal static readonly RetryRule None = new();

    /// <summary>Retries after the first attempt.</summary>
    internal int MaxRetries { get; init; }

    /// <summary>The backoff before the first retry; each later retry doubles it, up to <see cref="MaxDelay"/>.</summary>
    internal TimeSpan BaseDelay { get; init; }

    /// <summary>The longest backoff before any one retry.</summary>
    internal TimeSpan MaxDelay { get; init; }

    /// <summary>Whether each backoff is a random duration between zero and its exponential value.</summary>
    internal bool UseJitter { get; init; }

    /// <summary>The response statuses that count as transient failures.</summary>
    internal IReadOnlyCollection<int> RetryableStatusCodes { get; init; } = Array.Empty<int>();

    /// <summary>The transient statuses that are sent again only after a usable <c>Retry-After</c>, so never when <see cref="RetryAfterLimit"/> is null.</summary>
    internal IReadOnlyCollection<int> StatusCodesNeedingRetryAfter { get; init; } = Array.Empty<int>();

    /// <summary>The methods that may be sent again, or null when every method may.</summary>
    internal IReadOnlyCollection<HttpMethod>? RetryableMethods { get; init; }

    /// <summary>
    /// The longest <c>Retry-After</c> the rule waits, or null when it ignores the header. A usable value up to it replaces
    /// the backoff; a longer one ends the retries.
    /// </summary>
    internal TimeSpan? RetryAfterLimit { get; init; }

    /// <summary>Whether the n-th retry carries <c>X-Retry-Count: n</c>.</summary>
    internal bool CountsRetries { get; init; }

    /// <summary>Whether an attempt that the HTTP client timed out, rather than the caller cancelled, counts as a transient failure.</summary>
    internal bool RetriesTimedOutAttempts { get; init; }

    /// <summary>The rule a caller's <see cref="RetryOptions"/> describes: every method, its statuses and delays, no <c>Retry-After</c>.</summary>
    internal static RetryRule Of(RetryOptions options) => new()
    {
        MaxRetries = options.MaxRetries,
        BaseDelay = options.BaseDelay,
        MaxDelay = options.MaxDelay,
        UseJitter = options.UseJitter,
        RetryableStatusCodes = options.RetryableStatusCodes
    };

    /// <summary>
    /// The wait before sending a failed attempt again, or null when its outcome is final.
    /// </summary>
    /// <param name="method">The method of the attempt.</param>
    /// <param name="response">The response of the attempt, or null when it failed before one arrived.</param>
    /// <param name="retriesSoFar">How many retries were already sent.</param>
    /// <param name="clock">The clock an HTTP-date <c>Retry-After</c> is measured against.</param>
    internal TimeSpan? DelayBeforeRetry(HttpMethod method, HttpResponseMessage? response, int retriesSoFar, TimeProvider clock)
    {
        if (retriesSoFar >= this.MaxRetries || !this.Permits(method) || !this.IsTransient(response))
            return null;

        var retryAfter = this.UsableRetryAfter(response, clock);
        if (retryAfter is null)
            return this.NeedsRetryAfter(response) ? null : this.Backoff(retriesSoFar + 1);

        return retryAfter <= this.RetryAfterLimit ? retryAfter : null;
    }

    private bool Permits(HttpMethod method) => this.RetryableMethods?.Contains(method) ?? true;

    private bool IsTransient(HttpResponseMessage? response) =>
        response is null || this.RetryableStatusCodes.Contains((int) response.StatusCode);

    private bool NeedsRetryAfter(HttpResponseMessage? response) =>
        response is not null && this.StatusCodesNeedingRetryAfter.Contains((int) response.StatusCode);

    private TimeSpan? UsableRetryAfter(HttpResponseMessage? response, TimeProvider clock)
    {
        var header = this.RetryAfterLimit is null ? null : response?.Headers.RetryAfter;
        var wait = header is null ? null : WaitOf(header, clock);
        return wait > TimeSpan.Zero ? wait : null;
    }

    private static TimeSpan? WaitOf(RetryConditionHeaderValue header, TimeProvider clock) =>
        header.Date is { } date ? date - clock.GetUtcNow() : header.Delta;

    private TimeSpan Backoff(int retry)
    {
        var exponentialMs = this.BaseDelay.TotalMilliseconds * Math.Pow(2, retry - 1);
        var cappedMs = Math.Min(exponentialMs, this.MaxDelay.TotalMilliseconds);
        var delayMs = this.UseJitter ? RandomProvider.Value!.NextDouble() * cappedMs : cappedMs;
        return TimeSpan.FromMilliseconds(delayMs);
    }
}
