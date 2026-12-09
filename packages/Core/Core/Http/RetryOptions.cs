using System;
using System.Collections.Generic;

namespace Supabase.Core.Http;

/// <summary>Retry policy applied by <see cref="RetryExecutor"/> around a request.</summary>
public sealed record RetryOptions
{
    /// <summary>Retry attempts after the initial request. Default 0 sends each request once, without retries.</summary>
    public int MaxRetries { get; init; }

    /// <summary>Delay before the first retry; each later retry doubles it, capped at <see cref="MaxDelay"/>. Default 200 ms.</summary>
    public TimeSpan BaseDelay { get; init; } = TimeSpan.FromMilliseconds(200);

    /// <summary>Upper bound on the backoff delay between attempts. Default 5 seconds.</summary>
    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Randomizes each backoff delay between zero and its exponential value so clients don't retry in step. Default true.</summary>
    public bool UseJitter { get; init; } = true;

    /// <summary>
    /// HTTP status codes treated as transient and worth retrying. A request that fails with an
    /// <see cref="System.Net.Http.HttpRequestException"/>, before any response arrives, is retried too.
    /// Default 408, 429, 500, 502, 503 and 504.
    /// </summary>
    public IReadOnlyCollection<int> RetryableStatusCodes { get; init; } = new HashSet<int> { 408, 429, 500, 502, 503, 504 };
}
