using Supabase.Realtime.Socket;
using System;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Interfaces;
using Supabase.Realtime.Broadcast;
using Supabase.Realtime.Exceptions;
using static Supabase.Realtime.Constants;

namespace Supabase.Realtime.Interfaces;

/// <summary>
/// The websocket connection a Realtime client sends and receives messages through.
/// </summary>
public interface IRealtimeSocket: IGettableHeaders
{
    /// <summary>
    /// Whether the websocket connection is running.
    /// </summary>
    bool IsConnected { get; }
        
    /// <summary>
    /// Handles an error on the socket.
    /// </summary>
    /// <param name="sender">The socket the error happened on.</param>
    /// <param name="exception">The error.</param>
    delegate void ErrorEventHandler(IRealtimeSocket sender, RealtimeException exception);
        
    /// <summary>
    /// Handles a change of the socket's state.
    /// </summary>
    /// <param name="sender">The socket whose state changed.</param>
    /// <param name="state">The new state.</param>
    delegate void StateEventHandler(IRealtimeSocket sender, SocketState state);

    /// <summary>
    /// Handles a message the socket received.
    /// </summary>
    /// <param name="sender">The socket that received the message.</param>
    /// <param name="message">The message.</param>
    delegate void MessageEventHandler(IRealtimeSocket sender, SocketResponse message);

    /// <summary>
    /// Handles the server's reply to a heartbeat.
    /// </summary>
    /// <param name="sender">The socket that received the reply.</param>
    /// <param name="heartbeat">The reply.</param>
    delegate void HeartbeatEventHandler(IRealtimeSocket sender, SocketResponse heartbeat);

    /// <summary>
    /// Adds a handler called when the socket's state changes.
    /// </summary>
    /// <param name="handler">The handler to add.</param>
    void AddStateChangedHandler(StateEventHandler handler);

    /// <summary>
    /// Removes a handler added with <see cref="AddStateChangedHandler"/>.
    /// </summary>
    /// <param name="handler">The handler to remove.</param>
    void RemoveStateChangedHandler(StateEventHandler handler);

    /// <summary>
    /// Removes every handler added with <see cref="AddStateChangedHandler"/>.
    /// </summary>
    void ClearStateChangedHandlers();

    /// <summary>
    /// Adds a handler called for every message the socket receives, other than heartbeat replies.
    /// </summary>
    /// <param name="handler">The handler to add.</param>
    void AddMessageReceivedHandler(MessageEventHandler handler);

    /// <summary>
    /// Removes a handler added with <see cref="AddMessageReceivedHandler"/>.
    /// </summary>
    /// <param name="handler">The handler to remove.</param>
    void RemoveMessageReceivedHandler(MessageEventHandler handler);

    /// <summary>
    /// Removes every handler added with <see cref="AddMessageReceivedHandler"/>.
    /// </summary>
    void ClearMessageReceivedHandlers();

    /// <summary>
    /// Adds a handler called when the server replies to a heartbeat.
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
    /// Adds a handler called when the socket errors.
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
    /// Sends a heartbeat and measures how long the server takes to reply.
    /// </summary>
    /// <returns>A task whose result is the round trip time in milliseconds.</returns>
    Task<double> GetLatency();

    /// <summary>
    /// Opens the websocket connection. Does nothing when it is already running.
    /// </summary>
    /// <returns>A task that completes once the connection has started.</returns>
    /// <exception cref="RealtimeException"><see cref="Disconnect"/> was called before the connection opened.</exception>
    Task Connect();

    /// <summary>
    /// Closes the websocket connection and stops reconnecting.
    /// </summary>
    /// <param name="code">The close status sent to the server.</param>
    /// <param name="reason">The close reason sent to the server.</param>
    void Disconnect(WebSocketCloseStatus code = WebSocketCloseStatus.NormalClosure, string reason = "");

    /// <summary>
    /// Generates a unique message ref, which pairs a message sent on the socket with the server's reply.
    /// </summary>
    /// <returns>The new ref.</returns>
    string MakeMsgRef();
        
    /// <summary>
    /// Sends <paramref name="data"/> to the server, or holds it in a buffer until the connection is back when it is
    /// not running.
    /// </summary>
    /// <param name="data">The message to send.</param>
    void Push(SocketRequest data);
        
    /// <summary>
    /// The phoenix specific reply event name for a message.
    /// </summary>
    /// <param name="msgRef"></param>
    /// <returns></returns>
    internal string ReplyEventName(string msgRef);

    /// <summary>
    /// Broadcasts through the Realtime REST API.
    /// </summary>
    internal Task HttpSendAsync(RealtimeChannel channel, string eventName, object payload, BroadcastPersistence? persistence, CancellationToken cancellationToken);
}