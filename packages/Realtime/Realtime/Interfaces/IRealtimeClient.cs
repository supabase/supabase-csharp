using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading.Tasks;
using Supabase.Core.Interfaces;
using Supabase.Realtime.Channel;
using Supabase.Realtime.Exceptions;
using static Supabase.Realtime.Constants;

namespace Supabase.Realtime.Interfaces;

/// <summary>
/// A client that connects to a Realtime server over one websocket and manages the channels that share it.
/// </summary>
/// <typeparam name="TSocket">The socket type the client connects through.</typeparam>
/// <typeparam name="TChannel">The channel type the client creates.</typeparam>
/// <example>
/// <code><![CDATA[
/// await realtime.ConnectAsync();
/// var channel = realtime.Channel("room");
/// await channel.Subscribe();
/// ]]></code>
/// </example>
public interface IRealtimeClient<TSocket, TChannel> : IGettableHeaders
    where TSocket : IRealtimeSocket
    where TChannel : IRealtimeChannel
{
    /// <summary>
    /// The options initializing this client.
    /// </summary>
    ClientOptions Options { get; }

    /// <summary>
    /// The JSON serializer options the client encodes and decodes socket messages with.
    /// </summary>
    JsonSerializerOptions SerializerSettings { get; }

    /// <summary>
    /// The socket the client is connected through, or null before <see cref="ConnectAsync"/> and after
    /// <see cref="Disconnect"/>.
    /// </summary>
    IRealtimeSocket? Socket { get; }

    /// <summary>
    /// The current state of the connection.
    /// </summary>
    ConnectionState ConnectionState { get; }

    /// <summary>
    /// The client's channels, keyed by topic.
    /// </summary>
    ReadOnlyDictionary<string, TChannel> Subscriptions { get; }

    /// <summary>
    /// Handles a change of the socket's state, which is also the client's state.
    /// </summary>
    /// <param name="sender">The client whose socket changed state.</param>
    /// <param name="state">The new state.</param>
    delegate void SocketStateEventHandler(IRealtimeClient<TSocket, TChannel> sender, SocketState state);

    /// <summary>
    /// Adds a handler called when the socket's state changes. Adding the same handler twice has no effect.
    /// </summary>
    /// <param name="handler">The handler to add.</param>
    void AddStateChangedHandler(SocketStateEventHandler handler);

    /// <summary>
    /// Removes a handler added with <see cref="AddStateChangedHandler"/>.
    /// </summary>
    /// <param name="handler">The handler to remove.</param>
    void RemoveStateChangedHandler(SocketStateEventHandler handler);

    /// <summary>
    /// Removes every handler added with <see cref="AddStateChangedHandler"/>.
    /// </summary>
    void ClearStateChangedHandlers();

    /// <summary>
    /// Handles a heartbeat event.
    /// </summary>
    /// <param name="sender">The client that sent the heartbeat.</param>
    /// <param name="status">What happened to the heartbeat.</param>
    /// <param name="latency">The round trip time, set only when the server answered or rejected the heartbeat.</param>
    delegate void HeartbeatEventHandler(IRealtimeClient<TSocket, TChannel> sender, HeartbeatStatus status, TimeSpan? latency);

    /// <summary>
    /// Adds a handler called each time a heartbeat is sent, answered, rejected or times out.
    /// </summary>
    /// <param name="handler">The handler to add.</param>
    void AddHeartbeatHandler(HeartbeatEventHandler handler);

    /// <summary>
    /// Removes a handler added with <see cref="AddHeartbeatHandler"/>.
    /// </summary>
    /// <param name="handler">The handler to remove.</param>
    void RemoveHeartbeatHandler(HeartbeatEventHandler handler);

    /// <summary>
    /// Removes every handler added with <see cref="AddHeartbeatHandler"/>.
    /// </summary>
    void ClearHeartbeatHandlers();

    /// <summary>
    /// Checks the connection now instead of waiting for the next heartbeat, and reconnects when no reply arrives within
    /// <see cref="ClientOptions.ProbeTimeout"/>. Call it when the app returns to the foreground.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// void OnApplicationPause(bool paused)
    /// {
    ///     if (!paused) supabase.Realtime.ProbeConnection();
    /// }
    /// ]]></code>
    /// </example>
    void ProbeConnection();

    /// <summary>
    /// Adds a handler that receives the client's debug messages, for example to forward them to a logger. Every
    /// Realtime client in the process shares the same debug handlers.
    /// </summary>
    /// <param name="handler">The handler to add.</param>
    void AddDebugHandler(IRealtimeDebugger.DebugEventHandler handler);

    /// <summary>
    /// Removes a handler added with <see cref="AddDebugHandler"/>.
    /// </summary>
    /// <param name="handler">The handler to remove.</param>
    void RemoveDebugHandler(IRealtimeDebugger.DebugEventHandler handler);

    /// <summary>
    /// Removes every debug handler.
    /// </summary>
    void ClearDebugHandlers();

    /// <summary>
    /// Returns the public channel named <paramref name="channelName"/>, creating it when the client has none with
    /// that topic. Call <see cref="IRealtimeChannel.Subscribe"/> on it to join.
    /// </summary>
    /// <param name="channelName">
    /// The name of the channel. The topic is the name prefixed with <c>realtime:</c>; a name that already starts
    /// with <c>realtime:</c> is used as it is.
    /// </param>
    /// <returns>The channel; the existing one when the client already has a channel with this topic.</returns>
    /// <example>
    /// <code><![CDATA[
    /// var channel = realtime.Channel("room");
    /// var broadcast = channel.Register<BaseBroadcast>();
    /// broadcast.AddBroadcastEventHandler((_, message) => Console.WriteLine(message?.Event));
    /// await channel.Subscribe();
    /// ]]></code>
    /// </example>
    TChannel Channel(string channelName);

    /// <summary>
    /// Initializes a private channel: one the server authorizes against its Row Level Security policies on
    /// <c>realtime.messages</c>. The join carries the client's current access token, the one set by
    /// <see cref="SetAuth"/> or returned by <see cref="ClientOptions.RetrieveAccessToken"/>, so a policy using
    /// <c>auth.uid()</c> sees the signed-in user. To join with a token from another source, use
    /// <see cref="Channel(string, ChannelOptions)"/> with <see cref="ChannelOptions.Private"/>.
    /// </summary>
    /// <param name="channelName">
    /// The name of the channel. The topic is the name prefixed with <c>realtime:</c>; a name that already starts
    /// with <c>realtime:</c> is used as it is.
    /// </param>
    /// <returns>The channel; the existing one when the client already has a channel with this topic.</returns>
    /// <example>
    /// <code><![CDATA[
    /// await client.Realtime.ConnectAsync();
    /// var channel = client.Realtime.PrivateChannel($"user:{userId}");
    /// await channel.Subscribe();
    /// ]]></code>
    /// </example>
    TChannel PrivateChannel(string channelName);

    /// <summary>
    /// Returns the channel named <paramref name="channelName"/>, creating it with <paramref name="options"/> when
    /// the client has none with that topic.
    /// </summary>
    /// <param name="channelName">
    /// The name of the channel. The topic is the name prefixed with <c>realtime:</c>; a name that already starts
    /// with <c>realtime:</c> is used as it is.
    /// </param>
    /// <param name="options">The options of the new channel, such as <see cref="ChannelOptions.Private"/>. Ignored when the channel already exists.</param>
    /// <returns>The channel; the existing one when the client already has a channel with this topic.</returns>
    TChannel Channel(string channelName, ChannelOptions options);

    /// <summary>
    /// Returns a public channel that listens to every postgres_changes event on a table, creating it when the client
    /// has none with the topic built from the arguments, such as <c>realtime:public:todos:id=eq.1</c>. Prefer
    /// <see cref="Channel(string)"/> with <see cref="IRealtimeChannel.OnPostgresChange"/>.
    /// </summary>
    /// <param name="database">The first part of the topic.</param>
    /// <param name="schema">The Postgres schema to listen to.</param>
    /// <param name="table">The table to listen to.</param>
    /// <param name="column">The column of the row filter. The filter applies only when <paramref name="value"/> is set too.</param>
    /// <param name="value">The value <paramref name="column"/> must equal.</param>
    /// <param name="parameters">Extra parameters sent with the postgres_changes listener.</param>
    /// <returns>The channel; the existing one when the client already has a channel with this topic.</returns>
    TChannel Channel(string database = "realtime", string schema = "public", string table = "*",
        string? column = null, string? value = null, Dictionary<string, string>? parameters = null);

    /// <summary>
    /// Starts connecting the socket and returns without waiting. Prefer <see cref="ConnectAsync"/>.
    /// </summary>
    /// <param name="callback">Called with the client once the socket opens, or with the error when it fails.</param>
    /// <returns>This client.</returns>
    IRealtimeClient<TSocket, TChannel> Connect(
        Action<IRealtimeClient<TSocket, TChannel>, RealtimeException?>? callback = null);

    /// <summary>
    /// Connects the socket. Does nothing when the client already has a socket. Before connecting, it fetches the access
    /// token from <see cref="ClientOptions.RetrieveAccessToken"/> when that is set.
    /// </summary>
    /// <returns>A task that completes with this client once the socket is open.</returns>
    /// <exception cref="RealtimeException">The socket failed to open, or <see cref="Disconnect"/> was called before it opened.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var realtime = new Client("wss://your-project.supabase.co/realtime/v1", new ClientOptions { Parameters = { ApiKey = publishableKey } });
    /// await realtime.ConnectAsync();
    /// ]]></code>
    /// </example>
    Task<IRealtimeClient<TSocket, TChannel>> ConnectAsync();

    /// <summary>
    /// Closes the socket, when there is one, and unsubscribes every channel.
    /// </summary>
    /// <param name="code">The close status sent to the server.</param>
    /// <param name="reason">The close reason sent to the server.</param>
    /// <returns>This client.</returns>
    IRealtimeClient<TSocket, TChannel> Disconnect(WebSocketCloseStatus code = WebSocketCloseStatus.NormalClosure,
        string reason = "Programmatic Disconnect");

    /// <summary>
    /// Unsubscribes <paramref name="channel"/> when it is open and removes it from <see cref="Subscriptions"/>.
    /// </summary>
    /// <param name="channel">The channel to remove.</param>
    void Remove(TChannel channel);

    /// <summary>
    /// Unsubscribes from every channel and disconnects from the <see cref="Socket"/>.
    /// </summary>
    void RemoveAll();

    /// <summary>
    /// Sets the access token that channels join with, and sends it to every joined channel so the server applies its
    /// Row Level Security policies for that user.
    /// </summary>
    /// <param name="jwt">The access token.</param>
    void SetAuth(string jwt);
}
