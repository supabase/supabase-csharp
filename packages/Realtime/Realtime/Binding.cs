using Supabase.Realtime.Interfaces;
using Supabase.Realtime.PostgresChanges;

namespace Supabase.Realtime;

/// <summary>
/// Pairs a channel's postgres_changes listener with its handler and the id the server gave the listener.
/// <see cref="RealtimeChannel"/> keeps one per listener.
/// </summary>
public class Binding
{
    /// <summary>
    /// The listener: the schema, table, filter and change type sent with the join.
    /// </summary>
    public PostgresChangesOptions? Options { get; set; }

    /// <summary>
    /// The handler called with the listener's changes, or null until one is added.
    /// </summary>
    public IRealtimeChannel.PostgresChangesHandler? Handler { get; set; }
    
    /// <summary>
    /// The change type the handler receives.
    /// </summary>
    public PostgresChangesOptions.ListenType? ListenType { get; set; }

    /// <summary>
    /// The id the server gave the listener in its reply to the join. A change reaches the handler when the change's
    /// ids include this one.
    /// </summary>
    public int? Id { get; set; }
}