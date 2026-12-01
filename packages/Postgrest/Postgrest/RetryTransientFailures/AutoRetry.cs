namespace Supabase.Postgrest.RetryTransientFailures;

/// <summary>
/// Whether the client sends a read again after a transient failure. The rule is fixed: a <c>GET</c> or <c>HEAD</c> that fails
/// with a network error, a timed-out attempt, or status 503 or 520 gets up to three retries, after a random backoff of up to
/// 1, 2 and 4 seconds or after the response's <c>Retry-After</c> when it is 30 seconds or less. Writes are never sent twice.
/// </summary>
public enum AutoRetry
{
    /// <summary>Retries reads after a transient failure. The default.</summary>
    Enabled,

    /// <summary>Sends every request once.</summary>
    Disabled
}
