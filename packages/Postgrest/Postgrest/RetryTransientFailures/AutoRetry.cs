namespace Supabase.Postgrest.RetryTransientFailures;

/// <summary>
/// Whether the client sends a read again after a transient failure. The rule is fixed: a <c>GET</c> or <c>HEAD</c> that fails
/// with a network error, a timed-out attempt, or status 503 or 520 gets up to three retries, after a random backoff of up to
/// 1, 2 and 4 seconds or after the response's <c>Retry-After</c> when it is 30 seconds or less. A transient failure never sends
/// a write again. Renewing an access token that PostgREST rejected with <c>401</c> can send a write again, which is safe because
/// PostgREST rejects the token before it runs the query (see <see cref="ClientOptions.RetrieveAccessToken"/>).
/// </summary>
public enum AutoRetry
{
    /// <summary>Retries reads after a transient failure. The default.</summary>
    Enabled,

    /// <summary>Sends every request once: no retry after a transient failure and no access token renewal.</summary>
    Disabled
}
