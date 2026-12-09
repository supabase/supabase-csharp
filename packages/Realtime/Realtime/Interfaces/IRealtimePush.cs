using System;
using Supabase.Realtime.Socket;

namespace Supabase.Realtime.Interfaces;

/// <summary>
/// A message sent on a channel, with its reply and timeout.
/// </summary>
/// <typeparam name="TChannel">The channel type the message is sent on.</typeparam>
/// <typeparam name="TSocketResponse">The type of the server's reply.</typeparam>
public interface IRealtimePush<TChannel, TSocketResponse>
    where TChannel : IRealtimeChannel
    where TSocketResponse : IRealtimeSocketResponse
{
    /// <summary>
    /// Handles the server's reply to a push.
    /// </summary>
    /// <param name="sender">The push that got the reply.</param>
    /// <param name="message">The reply.</param>
    delegate void MessageEventHandler(IRealtimePush<TChannel, TSocketResponse> sender, TSocketResponse message);

    /// <summary>
    /// Adds a handler called when the server replies to the push.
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
    void ClearMessageReceivedHandler();

    /// <summary>
    /// The channel the push is sent on.
    /// </summary>
    TChannel Channel { get; }

    /// <summary>
    /// The event name of the push.
    /// </summary>
    string EventName { get; }

    /// <summary>
    /// Whether the push has been sent.
    /// </summary>
    bool IsSent { get; }

    /// <summary>
    /// The message last sent, or null before the push is sent.
    /// </summary>
    SocketRequest? Message { get; }

    /// <summary>
    /// The payload, also carried by <see cref="Message"/>.
    /// </summary>
    object? Payload { get; }

    /// <summary>
    /// The ref that pairs the push with the server's reply. A new one is made each time the push is sent.
    /// </summary>
    string? Ref { get; }

    /// <summary>
    /// The server's reply, or null until it arrives.
    /// </summary>
    IRealtimeSocketResponse? Response { get; }

    /// <summary>
    /// Raised when the server has not replied within the push's timeout.
    /// </summary>
    event EventHandler? OnTimeout;

    /// <summary>
    /// Sends the push again with a new ref.
    /// </summary>
    /// <param name="timeoutMs">How long to wait for the server's reply, in milliseconds.</param>
    void Resend(int timeoutMs = 10000);

    /// <summary>
    /// Sends the push and starts its timeout.
    /// </summary>
    void Send();
}