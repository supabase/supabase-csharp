using System;
using System.Collections.Generic;
using System.Net.Http;
using Supabase.Core.Http;

namespace Supabase.Storage.RetryTransientFailures;

/// <summary>The retry rule a bucket or object request is sent with, from the client's settings and whether the request only reads.</summary>
internal static class RequestRetry
{
    private static readonly RetryRule Reads = new()
    {
        BaseDelay = TimeSpan.FromMilliseconds(500),
        MaxDelay = TimeSpan.FromSeconds(20),
        UseJitter = true,
        RetryableStatusCodes = new HashSet<int> { 408, 429, 500, 502, 503, 504, 520, 521, 522, 523, 524, 530 },
        StatusCodesNeedingRetryAfter = new HashSet<int> { 429 },
        RetryableMethods = new HashSet<HttpMethod> { HttpMethod.Get, HttpMethod.Head },
        RetryAfterLimit = TimeSpan.FromSeconds(20),
        CountsRetries = true,
        RetriesTimedOutAttempts = true
    };

    private static readonly RetryRule Listings = Reads with { RetryableMethods = null };

    /// <summary>
    /// Nothing when the client allows one attempt, the caller's <see cref="ClientOptions.LegacyRetry"/> when it allows a retry,
    /// and otherwise the transient-failure rule with the client's attempt count.
    /// </summary>
    /// <param name="options">The client's settings.</param>
    internal static RetryRule For(ClientOptions options) => WithAttemptsOf(options, Reads);

    /// <summary>The same as <see cref="For"/>, for a listing: a <c>POST</c> that only reads.</summary>
    /// <param name="options">The client's settings.</param>
    internal static RetryRule ForListing(ClientOptions options) => WithAttemptsOf(options, Listings);

    private static RetryRule WithAttemptsOf(ClientOptions options, RetryRule rule)
    {
        if (options.MaxAttempts <= 1)
            return RetryRule.None;

        if (options.LegacyRetry.MaxRetries > 0)
            return RetryRule.Of(options.LegacyRetry);

        return rule with { MaxRetries = options.MaxAttempts - 1 };
    }
}
