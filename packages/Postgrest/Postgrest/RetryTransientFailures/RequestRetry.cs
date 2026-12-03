using System;
using System.Collections.Generic;
using System.Net.Http;
using Supabase.Core.Http;

namespace Supabase.Postgrest.RetryTransientFailures;

/// <summary>The retry rule a database request is sent with, from the client's settings and the request's own override.</summary>
internal static class RequestRetry
{
    private static readonly RetryRule TransientFailures = new()
    {
        MaxRetries = 3,
        BaseDelay = TimeSpan.FromSeconds(1),
        MaxDelay = TimeSpan.FromSeconds(30),
        UseJitter = true,
        RetryableStatusCodes = new HashSet<int> { 503, 520 },
        RetryableMethods = new HashSet<HttpMethod> { HttpMethod.Get, HttpMethod.Head },
        RetryAfterLimit = TimeSpan.FromSeconds(30),
        CountsRetries = true,
        RetriesTimedOutAttempts = true
    };

    /// <summary>
    /// The request's override when it has one. Otherwise nothing when the client disabled retries, the caller's
    /// <see cref="ClientOptions.LegacyRetry"/> when it allows a retry, and the transient-failure rule by default.
    /// </summary>
    /// <param name="options">The client's settings.</param>
    /// <param name="requested">The request's override, or null when it has none.</param>
    internal static RetryRule For(ClientOptions options, AutoRetry? requested) =>
        requested switch
        {
            AutoRetry.Disabled => RetryRule.None,
            AutoRetry.Enabled => TransientFailures,
            _ => ForClient(options)
        };

    private static RetryRule ForClient(ClientOptions options)
    {
        if (options.AutoRetry == AutoRetry.Disabled)
            return RetryRule.None;

        return options.LegacyRetry.MaxRetries > 0 ? RetryRule.Of(options.LegacyRetry) : TransientFailures;
    }
}
