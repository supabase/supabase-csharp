using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Realtime.Broadcast;
using Supabase.Realtime.Channel;
using Supabase.Realtime.Exceptions;
using Supabase.Realtime.Models;
using Supabase.Realtime.PostgresChanges;
using Supabase.Realtime.Presence;
using Supabase.Realtime.Socket;
using static Supabase.Realtime.Constants;
using static Supabase.Realtime.PostgresChanges.PostgresChangesOptions;

namespace Supabase.Realtime.Interfaces;

/// <summary>
/// A channel on a Realtime server: a topic the client joins to send and receive broadcasts, track presence and
/// listen to Postgres changes.
/// </summary>
/// <example>
/// <code><![CDATA[
/// var channel = realtime.Channel("room");
/// channel.OnPostgresChange((_, change) => Console.WriteLine(change.Payload?.Data?.Table),
///     PostgresChangesOptions.ListenType.All, new PostgresChangesFilter { Table = "messages" });
/// await channel.Subscribe();
/// ]]></code>
/// </example>
public interface IRealtimeChannel
{
    /// <summary>
    /// Handles a message the channel received.
    /// </summary>
    /// <param name="sender">The channel that received the message.</param>
    /// <param name="message">The message.</param>
    delegate void MessageReceivedHandler(IRealtimeChannel sender, SocketResponse message);

    /// <summary>
    /// Handles a change of the channel's state.
    /// </summary>
    /// <param name="sender">The channel whose state changed.</param>
    /// <param name="state">The new state.</param>
    delegate void StateChangedHandler(IRealtimeChannel sender, ChannelState state);

    /// <summary>
    /// Handles a Postgres change the channel received.
    /// </summary>
    /// <param name="sender">The channel that received the change.</param>
    /// <param name="change">The change.</param>
    delegate void PostgresChangesHandler(IRealtimeChannel sender, PostgresChangesResponse change);

    /// <summary>
    /// Handles an error on the channel, such as a failed or timed out join.
    /// </summary>
    /// <param name="sender">The channel the error happened on.</param>
    /// <param name="exception">The error.</param>
    delegate void ErrorEventHandler(IRealtimeChannel sender, RealtimeException exception);

    /// <summary>
    /// Handles a system message the server sent on the channel.
    /// </summary>
    /// <param name="sender">The channel that received the message.</param>
    /// <param name="message">The message.</param>
    delegate void SystemMessageHandler(IRealtimeChannel sender, SystemMessage message);

    /// <summary>
    /// Whether the channel has joined at least once.
    /// </summary>
    bool HasJoinedOnce { get; }

    /// <summary>
    /// Whether <see cref="State"/> is <see cref="ChannelState.Closed"/>.
    /// </summary>
    bool IsClosed { get; }

    /// <summary>
    /// Whether <see cref="State"/> is <see cref="ChannelState.Errored"/>.
    /// </summary>
    bool IsErrored { get; }

    /// <summary>
    /// Whether <see cref="State"/> is <see cref="ChannelState.Joined"/>.
    /// </summary>
    bool IsJoined { get; }

    /// <summary>
    /// Whether <see cref="State"/> is <see cref="ChannelState.Joining"/>.
    /// </summary>
    bool IsJoining { get; }

    /// <summary>
    /// Whether <see cref="State"/> is <see cref="ChannelState.Leaving"/>.
    /// </summary>
    bool IsLeaving { get; }

    /// <summary>
    /// The options the channel was created with.
    /// </summary>
    ChannelOptions Options { get; }

    /// <summary>
    /// The broadcast options sent when the channel joins, set by <c>Register</c> before <see cref="Subscribe"/>.
    /// </summary>
    BroadcastOptions? BroadcastOptions { get; }

    /// <summary>
    /// The presence options sent when the channel joins, set by <c>Register</c> before <see cref="Subscribe"/>.
    /// Null when presence was not registered.
    /// </summary>
    PresenceOptions? PresenceOptions { get; }

    /// <summary>
    /// The postgres_changes listeners sent when the channel joins, added before <see cref="Subscribe"/>.
    /// </summary>
    List<PostgresChangesOptions> PostgresChangesOptions { get; }

    /// <summary>
    /// The channel's current state.
    /// </summary>
    ChannelState State { get; }

    /// <summary>
    /// The channel's topic: its name prefixed with <c>realtime:</c>. The client keys its channels by topic.
    /// </summary>
    string Topic { get; }

    /// <summary>
    /// Adds a handler called when the channel's state changes.
    /// </summary>
    /// <param name="stateChangedHandler">The handler to add.</param>
    void AddStateChangedHandler(StateChangedHandler stateChangedHandler);

    /// <summary>
    /// Removes a handler added with <see cref="AddStateChangedHandler"/>.
    /// </summary>
    /// <param name="stateChangedHandler">The handler to remove.</param>
    void RemoveStateChangedHandler(StateChangedHandler stateChangedHandler);

    /// <summary>
    /// Removes every handler added with <see cref="AddStateChangedHandler"/>.
    /// </summary>
    void ClearStateChangedHandlers();

    /// <summary>
    /// Adds a handler called for every message the channel receives, whatever its event.
    /// </summary>
    /// <param name="messageReceivedHandler">The handler to add.</param>
    void AddMessageReceivedHandler(MessageReceivedHandler messageReceivedHandler);

    /// <summary>
    /// Removes a handler added with <see cref="AddMessageReceivedHandler"/>.
    /// </summary>
    /// <param name="messageReceivedHandler">The handler to remove.</param>
    void RemoveMessageReceivedHandler(MessageReceivedHandler messageReceivedHandler);

    /// <summary>
    /// Removes every handler added with <see cref="AddMessageReceivedHandler"/>.
    /// </summary>
    void ClearMessageReceivedHandlers();

    /// <summary>
    /// Registers a postgres_changes listener and its handler in a single call, then returns the channel
    /// so registrations can be chained before <see cref="Subscribe"/>. This is the idiomatic replacement
    /// for pairing <see cref="Register(PostgresChangesOptions)"/> with
    /// <see cref="AddPostgresChangeHandler"/>.
    /// </summary>
    /// <param name="postgresChangeHandler">The handler invoked when a matching change is received.</param>
    /// <param name="listenType">The change type to listen for.</param>
    /// <param name="filter">
    /// The schema, table and row filter to listen to. When omitted, listens to every table in the
    /// <c>public</c> schema.
    /// </param>
    /// <returns>The same channel, to allow chaining further registrations.</returns>
    /// <exception cref="RealtimeException">The channel is already joined or joining.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await client.Channel("public:todos")
    ///     .OnPostgresChange(
    ///         (_, change) => Console.WriteLine(change.Model<Todo>()),
    ///         PostgresChangesOptions.ListenType.Inserts,
    ///         new PostgresChangesFilter { Table = "todos" })
    ///     .Subscribe();
    /// ]]></code>
    /// </example>
    IRealtimeChannel OnPostgresChange(PostgresChangesHandler postgresChangeHandler, ListenType listenType,
        PostgresChangesFilter? filter = null);

    /// <summary>
    /// Adds a handler for the changes of <paramref name="listenType"/>, bound to a listener added with
    /// <see cref="Register(PostgresChangesOptions)"/> that has no handler yet. Prefer <see cref="OnPostgresChange"/>.
    /// </summary>
    /// <param name="listenType">The change type the handler receives.</param>
    /// <param name="postgresChangeHandler">The handler to add.</param>
    [Obsolete("Favor OnPostgresChange instead.")]
    void AddPostgresChangeHandler(ListenType listenType, PostgresChangesHandler postgresChangeHandler);

    /// <summary>
    /// Removes a postgres_changes handler and the listener binding it was added to.
    /// </summary>
    /// <param name="listenType">The change type the handler was added for.</param>
    /// <param name="postgresChangeHandler">The handler to remove.</param>
    void RemovePostgresChangeHandler(ListenType listenType, PostgresChangesHandler postgresChangeHandler);

    /// <summary>
    /// Removes every postgres_changes handler and listener binding.
    /// </summary>
    void ClearPostgresChangeHandlers();

    /// <summary>
    /// Adds a handler called when the channel errors, such as when a join fails or times out.
    /// </summary>
    /// <param name="handler">The handler to add.</param>
    void AddErrorHandler(ErrorEventHandler handler);

    /// <summary>
    /// Removes a handler added with <see cref="AddErrorHandler"/>.
    /// </summary>
    /// <param name="handler">The handler to remove.</param>
    void RemoveErrorHandler(ErrorEventHandler handler);

    /// <summary>
    /// Removes every handler added with <see cref="AddErrorHandler"/>.
    /// </summary>
    void ClearErrorHandlers();

    /// <summary>
    /// Add a handler for the server's system messages, such as the postgres_changes subscription result or that
    /// replication is ready (see <see cref="BroadcastOptions.ReplicationReady"/>).
    /// </summary>
    /// <param name="handler">The handler to add.</param>
    void AddSystemMessageHandler(SystemMessageHandler handler);

    /// <summary>
    /// Removes a handler added with <see cref="AddSystemMessageHandler"/>.
    /// </summary>
    /// <param name="handler">The handler to remove.</param>
    void RemoveSystemMessageHandler(SystemMessageHandler handler);

    /// <summary>
    /// Removes every handler added with <see cref="AddSystemMessageHandler"/>.
    /// </summary>
    void ClearSystemMessageHandlers();

    /// <summary>
    /// Returns the broadcast helper registered with <c>Register</c>.
    /// </summary>
    /// <returns>The broadcast helper, or null when broadcast was not registered.</returns>
    IRealtimeBroadcast? Broadcast();

    /// <summary>
    /// Returns the presence helper registered with <c>Register</c>.
    /// </summary>
    /// <returns>The presence helper, or null when presence was not registered.</returns>
    IRealtimePresence? Presence();

    /// <summary>
    /// Sends an event on the channel. Until the channel joins, the push waits in a buffer and is sent on join.
    /// </summary>
    /// <param name="eventName">The event name.</param>
    /// <param name="type">The message type, or null to leave it out.</param>
    /// <param name="payload">The payload, serialized to JSON.</param>
    /// <param name="timeoutMs">How long to wait for the server's reply, in milliseconds, before the push times out.</param>
    /// <returns>The push, to listen for its reply or timeout.</returns>
    /// <exception cref="RealtimeException"><see cref="Subscribe"/> was never called on the channel.</exception>
    Push Push(string eventName, string? type = null, object? payload = null, int timeoutMs = DefaultTimeout);

    /// <summary>
    /// Sends the join again. Does nothing while the channel is leaving.
    /// </summary>
    /// <param name="timeoutMs">How long to wait for the server's reply to the join, in milliseconds.</param>
    void Rejoin(int timeoutMs = DefaultTimeout);

    /// <summary>
    /// Sends an event on the channel and waits for the server's reply. A broadcast gets a reply only when
    /// <see cref="BroadcastOptions.BroadcastAck"/> is on; otherwise the task completes once the push is queued.
    /// </summary>
    /// <param name="eventType">The kind of event to send.</param>
    /// <param name="type">The message type, such as the broadcast event name, or null to leave it out.</param>
    /// <param name="payload">The payload, serialized to JSON.</param>
    /// <param name="timeoutMs">How long to wait for the server's reply, in milliseconds.</param>
    /// <returns>A task whose result is <c>false</c> when the server replied with an error, <c>true</c> otherwise.</returns>
    /// <exception cref="RealtimeException"><see cref="Subscribe"/> was never called on the channel, or the reply did not arrive in time.</exception>
    Task<bool> Send(ChannelEventName eventType, string? type, object payload, int timeoutMs = DefaultTimeout);

    /// <summary>
    /// Broadcasts through the REST API instead of the websocket, so the channel does not have to be subscribed.
    /// A <c>byte[]</c> is sent as raw binary, which this client's subscribers do not receive.
    /// </summary>
    /// <param name="eventName">The event name.</param>
    /// <param name="payload">The payload: a <c>byte[]</c> is sent as raw binary, anything else as JSON.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes once the server accepted the broadcast.</returns>
    /// <exception cref="RealtimeException">The server rejected the broadcast. <see cref="RealtimeException.StatusCode"/> holds the HTTP status.</exception>
    /// <exception cref="OperationCanceledException">The caller cancelled, or the request took longer than <see cref="ClientOptions.Timeout"/>.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var channel = client.Channel("cursor");
    /// await channel.HttpSendAsync("cursor", new MouseStatus { MouseX = 123, MouseY = 456 });
    /// ]]></code>
    /// </example>
    Task HttpSendAsync(string eventName, object payload, CancellationToken cancellationToken = default);

    /// <summary>
    /// Broadcasts through the REST API and asks the server to store the message for replay. Needs a private channel.
    /// The REST API has no acknowledgment: a broadcast the server delivered but did not store, because no policy lets
    /// the sender store it or storing it failed, still completes.
    /// </summary>
    /// <param name="eventName">The event name.</param>
    /// <param name="payload">The payload: a <c>byte[]</c> is sent as raw binary, anything else as JSON.</param>
    /// <param name="persistence">How long the server keeps the broadcast.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes once the server accepted the broadcast.</returns>
    /// <exception cref="RealtimeException">The channel is public, or the server rejected the broadcast, for instance a ttl longer than it allows.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="persistence"/> is null.</exception>
    /// <exception cref="OperationCanceledException">The caller cancelled, or the request took longer than <see cref="ClientOptions.Timeout"/>.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var channel = client.PrivateChannel("room");
    /// await channel.HttpSendPersistedAsync("chat", new { text = "hi" }, BroadcastPersistence.For(TimeSpan.FromHours(1)));
    /// ]]></code>
    /// </example>
    Task HttpSendPersistedAsync(string eventName, object payload, BroadcastPersistence persistence, CancellationToken cancellationToken = default);

    /// <summary>
    /// Turns on broadcast for the channel. Call it once, before <see cref="Subscribe"/>, to send and receive
    /// broadcasts.
    /// </summary>
    /// <param name="broadcastSelf">Whether the client receives the broadcasts it sends.</param>
    /// <param name="broadcastAck">Whether the server acknowledges each broadcast, so <see cref="IRealtimeBroadcast.Send"/> waits for it.</param>
    /// <typeparam name="TBroadcastResponse">The model received broadcasts are read into.</typeparam>
    /// <returns>The broadcast helper, to send broadcasts and add handlers.</returns>
    /// <exception cref="InvalidOperationException">Broadcast is already registered on the channel.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var broadcast = channel.Register<BaseBroadcast>(broadcastSelf: true);
    /// broadcast.AddBroadcastEventHandler((_, message) => Console.WriteLine(message?.Payload));
    /// await channel.Subscribe();
    /// await broadcast.Send("cursor", new { x = 1, y = 2 });
    /// ]]></code>
    /// </example>
    RealtimeBroadcast<TBroadcastResponse> Register<TBroadcastResponse>(bool broadcastSelf = false,
        bool broadcastAck = false) where TBroadcastResponse : BaseBroadcast;


    /// <summary>
    /// Turns on broadcast for the channel with <paramref name="options"/>. Call it once, before <see cref="Subscribe"/>.
    /// </summary>
    /// <param name="options">The broadcast options, such as replay of stored broadcasts.</param>
    /// <typeparam name="TBroadcastResponse">The model received broadcasts are read into.</typeparam>
    /// <returns>The broadcast helper, to send broadcasts and add handlers.</returns>
    /// <exception cref="InvalidOperationException">Broadcast is already registered on the channel, or <paramref name="options"/> asks for replay on a public channel.</exception>
    RealtimeBroadcast<TBroadcastResponse> Register<TBroadcastResponse>(BroadcastOptions options)
        where TBroadcastResponse : BaseBroadcast;

    /// <summary>
    /// Turns on presence for the channel. Call it once, before <see cref="Subscribe"/>, to track presence and
    /// receive the presence of other clients.
    /// </summary>
    /// <param name="presenceKey">The key this client's presence is tracked under.</param>
    /// <typeparam name="TPresenceResponse">The model presences are read into.</typeparam>
    /// <returns>The presence helper, to track presence and add handlers.</returns>
    /// <exception cref="InvalidOperationException">Presence is already registered on the channel.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var presence = channel.Register<UserPresence>(userId);
    /// presence.AddPresenceEventHandler(IRealtimePresence.EventType.Sync, (_, _) => Console.WriteLine(presence.CurrentState.Count));
    /// await channel.Subscribe();
    /// await presence.Track(new UserPresence { Name = "Ada" });
    /// ]]></code>
    /// </example>
    RealtimePresence<TPresenceResponse> Register<TPresenceResponse>(string presenceKey)
        where TPresenceResponse : BasePresence;

    /// <summary>
    /// Registers a <see cref="RealtimePresence{TPresenceResponse}"/> instance with the specified options.
    /// </summary>
    /// <typeparam name="TPresenceResponse">The model representing a presence payload.</typeparam>
    /// <param name="options">The presence options to configure the channel's behavior.</param>
    /// <returns>A <see cref="RealtimePresence{TPresenceResponse}"/> instance for managing presence state.</returns>
    /// <exception cref="InvalidOperationException">Presence is already registered on the channel.</exception>
    RealtimePresence<TPresenceResponse> Register<TPresenceResponse>(PresenceOptions options)
        where TPresenceResponse : BasePresence;

    /// <summary>
    /// Adds a postgres_changes listener, to pair with <see cref="AddPostgresChangeHandler"/>. Call it before
    /// <see cref="Subscribe"/>. Prefer <see cref="OnPostgresChange"/>.
    /// </summary>
    /// <param name="postgresChangesOptions">The schema, table, filter and change type to listen to.</param>
    /// <returns>This channel.</returns>
    /// <exception cref="RealtimeException">The channel is already joined or joining.</exception>
    [Obsolete("Favor OnPostgresChange instead.")]
    IRealtimeChannel Register(PostgresChangesOptions postgresChangesOptions);

    /// <summary>
    /// Asks the server to answer each join only once the postgres_changes listeners are streaming.
    /// </summary>
    void WaitForPostgresChanges();

    /// <summary>
    /// Same as <see cref="WaitForPostgresChanges()"/>, with the server waiting at most <paramref name="timeout"/>.
    /// </summary>
    /// <param name="timeout">How long the server waits at most, a positive whole number of milliseconds.</param>
    /// <exception cref="ArgumentException"><paramref name="timeout"/> is not a positive whole number of milliseconds.</exception>
    void WaitForPostgresChanges(TimeSpan timeout);

    /// <summary>
    /// Joins the channel, connecting the client first when it has no socket. Does nothing when the channel is
    /// already subscribed. With postgres_changes listeners, the join completes once the server confirms them.
    /// </summary>
    /// <param name="timeoutMs">How long to wait for the server's reply to the join, in milliseconds.</param>
    /// <returns>A task that completes with this channel once it has joined.</returns>
    /// <exception cref="RealtimeException">The server rejected the join, the join timed out, or the channel closed before it joined.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var channel = realtime.Channel("room");
    /// await channel.Subscribe();
    /// ]]></code>
    /// </example>
    Task<IRealtimeChannel> Subscribe(int timeoutMs = DefaultTimeout);

    /// <summary>
    /// Leaves the channel and closes it. The client forgets a closed channel, so <c>Channel</c> with the same name
    /// returns a new one.
    /// </summary>
    /// <returns>This channel.</returns>
    IRealtimeChannel Unsubscribe();
}
