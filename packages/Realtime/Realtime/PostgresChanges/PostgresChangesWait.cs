using System;
using System.Text.Json.Serialization;

namespace Supabase.Realtime.PostgresChanges;

/// <summary>
/// Asks the server to hold the reply to a join until the channel's postgres_changes listeners are streaming.
/// </summary>
internal sealed record PostgresChangesWait
{
    private const long ServerDefaultWaitMs = 15000;
    private const long RejectionBackoffMarginMs = 10000;

    private PostgresChangesWait(long? timeoutMs) => this.TimeoutMs = timeoutMs;

    public static PostgresChangesWait ForServerDefault { get; } = new((long?) null);

    public static PostgresChangesWait For(TimeSpan timeout) =>
        IsPositiveWholeMilliseconds(timeout)
            ? new PostgresChangesWait(timeout.Ticks / TimeSpan.TicksPerMillisecond)
            : throw new ArgumentException("The timeout of a postgres_changes wait must be a positive whole number of milliseconds.", nameof(timeout));

    [JsonPropertyName("wait")]
    public bool Wait => true;

    [JsonPropertyName("timeout")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? TimeoutMs { get; }

    /// <summary>
    /// Outlasts the server's wait plus the backoff it sleeps before it rejects the join.
    /// </summary>
    public int JoinTimeout(int subscribeTimeoutMs) =>
        (int) Math.Min(int.MaxValue, Math.Max(subscribeTimeoutMs, (this.TimeoutMs ?? ServerDefaultWaitMs) + RejectionBackoffMarginMs));

    private static bool IsPositiveWholeMilliseconds(TimeSpan timeout) =>
        timeout > TimeSpan.Zero && timeout.Ticks % TimeSpan.TicksPerMillisecond == 0;
}
