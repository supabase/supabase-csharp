using Supabase.Realtime.Socket;
using System;
using System.Threading.Tasks;
using Supabase.Realtime.Channel;
using Supabase.Realtime.Models;
using static Supabase.Realtime.Constants;

namespace Supabase.Realtime.Interfaces;

/// <summary>
/// The presence helper of a channel: tracks this client's presence and reports the presence of other clients.
/// </summary>
public interface IRealtimePresence
{
    /// <summary>
    /// Handles a presence event.
    /// </summary>
    /// <param name="sender">The presence helper that raised the event.</param>
    /// <param name="eventType">What happened.</param>
    delegate void PresenceEventHandler(IRealtimePresence sender, EventType eventType);

    /// <summary>
    /// The kinds of presence event.
    /// </summary>
    public enum EventType
    {
        /// <summary>
        /// The presence state changed, after a full state or a diff of joins and leaves.
        /// </summary>
        Sync,
        /// <summary>
        /// Presences joined.
        /// </summary>
        Join,
        /// <summary>
        /// Presences left.
        /// </summary>
        Leave
    }

    /// <summary>
    /// Makes this client visible to the channel's other clients with <paramref name="payload"/> as its state. Call it
    /// again to update the state.
    /// </summary>
    /// <param name="payload">This client's presence state, serialized to JSON.</param>
    /// <param name="timeoutMs">How long to wait for the server's reply, in milliseconds.</param>
    /// <returns>A task that completes with the push once the server replied.</returns>
    /// <exception cref="Supabase.Realtime.Exceptions.RealtimeException">The server did not reply in time.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var presence = channel.Register<UserPresence>(userId);
    /// await channel.Subscribe();
    /// await presence.Track(new UserPresence { Name = "Ada" });
    /// ]]></code>
    /// </example>
    Task<Push> Track(object? payload, int timeoutMs = DefaultTimeout);

    /// <summary>
    /// Removes this client's presence from the channel.
    /// </summary>
    /// <returns>A task that completes with the push once the server replied.</returns>
    /// <exception cref="Supabase.Realtime.Exceptions.RealtimeException">The server did not reply in time.</exception>
    Task<Push> Untrack();

    /// <summary>
    /// Adds a handler called when a presence event of <paramref name="eventType"/> happens.
    /// </summary>
    /// <param name="eventType">The kind of event the handler receives.</param>
    /// <param name="handler">The handler to add.</param>
    void AddPresenceEventHandler(EventType eventType, PresenceEventHandler handler);

    /// <summary>
    /// Removes a handler added with <see cref="AddPresenceEventHandler"/>.
    /// </summary>
    /// <param name="eventType">The kind of event the handler was added for.</param>
    /// <param name="handler">The handler to remove.</param>
    void RemovePresenceEventHandlers(EventType eventType, PresenceEventHandler handler);

    /// <summary>
    /// Removes the presence handlers of <paramref name="eventType"/>, or every presence handler when it is null.
    /// </summary>
    /// <param name="eventType">The kind of event to remove the handlers of, or null for all of them.</param>
    void ClearPresenceEventHandlers(EventType? eventType = null);
        
    internal void TriggerSync(SocketResponse response);
    internal void TriggerDiff(SocketResponse args);
}