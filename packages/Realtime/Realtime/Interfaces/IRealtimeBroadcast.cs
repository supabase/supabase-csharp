using System;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Realtime.Broadcast;
using Supabase.Realtime.Models;
using Supabase.Realtime.Socket;
using static Supabase.Realtime.Constants;

namespace Supabase.Realtime.Interfaces;

/// <summary>
/// The broadcast helper of a channel: sends broadcasts to the channel's other clients and receives theirs.
/// </summary>
public interface IRealtimeBroadcast
{
    /// <summary>
    /// Handles a received broadcast.
    /// </summary>
    /// <param name="sender">The broadcast helper that received the broadcast.</param>
    /// <param name="broadcast">The broadcast, or null when it could not be read.</param>
    delegate void BroadcastEventHandler(IRealtimeBroadcast sender, BaseBroadcast? broadcast);

    /// <summary>
    /// Adds a handler called for every broadcast the channel receives.
    /// </summary>
    /// <param name="broadcastEventHandler">The handler to add.</param>
    void AddBroadcastEventHandler(BroadcastEventHandler broadcastEventHandler);

    /// <summary>
    /// Removes a handler added with <see cref="AddBroadcastEventHandler"/>.
    /// </summary>
    /// <param name="broadcastEventHandler">The handler to remove.</param>
    void RemoveBroadcastEventHandler(BroadcastEventHandler broadcastEventHandler);

    /// <summary>
    /// Removes every handler added with <see cref="AddBroadcastEventHandler"/>.
    /// </summary>
    void ClearBroadcastEventHandlers();

    /// <summary>
    /// Sends a broadcast over the websocket. With <see cref="BroadcastOptions.BroadcastAck"/> on, waits for the
    /// server's acknowledgment.
    /// </summary>
    /// <param name="broadcastEventName">The event name. When <paramref name="payload"/> is a <see cref="BaseBroadcast"/> with no event, it is set to this name.</param>
    /// <param name="payload">The payload, serialized to JSON.</param>
    /// <param name="timeoutMs">How long to wait for the acknowledgment, in milliseconds, when the channel asked for one.</param>
    /// <returns>A task whose result is <c>false</c> when the server rejected the broadcast, <c>true</c> otherwise.</returns>
    /// <exception cref="Supabase.Realtime.Exceptions.RealtimeException">The channel was never subscribed, or the acknowledgment did not arrive in time.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var broadcast = channel.Register<BaseBroadcast>();
    /// await channel.Subscribe();
    /// await broadcast.Send("cursor", new { x = 1, y = 2 });
    /// ]]></code>
    /// </example>
    Task<bool> Send(string? broadcastEventName, object payload, int timeoutMs = DefaultTimeout);

    /// <summary>
    /// Sends a broadcast whose payload is bytes, in a binary frame. Needs a client that speaks
    /// <see cref="ProtocolVersion.V2"/>, and only subscribers that speak it too receive the broadcast; they read
    /// the bytes from <see cref="BaseBroadcast.BinaryPayload"/>.
    /// </summary>
    /// <param name="broadcastEventName">The event name, at most 255 bytes.</param>
    /// <param name="payload">The bytes to send.</param>
    /// <param name="timeoutMs">How long to wait for the acknowledgment, when the channel asked for one.</param>
    /// <returns>A task that completes once the broadcast is sent, or acknowledged when the channel asked for acknowledgments.</returns>
    /// <exception cref="Supabase.Realtime.Exceptions.RealtimeException">The client speaks protocol 1.0.0, the channel topic is longer than 255 bytes, or the server rejected the broadcast or did not acknowledge it in time.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="payload"/> is null.</exception>
    /// <exception cref="ArgumentException">The event name is longer than 255 bytes.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var broadcast = channel.Register<BaseBroadcast>();
    /// await channel.Subscribe();
    /// await broadcast.SendBinary("frame", bytes);
    /// ]]></code>
    /// </example>
    Task SendBinary(string broadcastEventName, byte[] payload, int timeoutMs = DefaultTimeout);

    /// <summary>
    /// Sends a broadcast that the server stores for replay. Needs a private channel and a client that speaks
    /// <see cref="ProtocolVersion.V2"/>. Unlike <see cref="Send"/>, it takes the payload itself, not a
    /// <see cref="BaseBroadcast"/>: a <c>byte[]</c> is sent as bytes, anything else as JSON. With
    /// <see cref="BroadcastOptions.BroadcastAck"/> on, the send waits for the acknowledgment and fails when the server
    /// did not store the broadcast, naming why in <see cref="Supabase.Realtime.Exceptions.RealtimeException.Reason"/>.
    /// </summary>
    /// <param name="eventName">The event name, at most 255 bytes.</param>
    /// <param name="payload">The payload: a <c>byte[]</c> is sent as bytes, anything else as JSON.</param>
    /// <param name="persistence">How long the server keeps the broadcast.</param>
    /// <param name="timeoutMs">How long to wait for the acknowledgment, when the channel asked for one.</param>
    /// <param name="cancellationToken">Stops the send before it goes out, or stops waiting for the acknowledgment.</param>
    /// <returns>A task that completes once the broadcast is sent, or stored when the channel asked for acknowledgments.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="persistence"/> is null.</exception>
    /// <exception cref="OperationCanceledException">The caller cancelled before the send went out or before the acknowledgment arrived.</exception>
    /// <exception cref="Supabase.Realtime.Exceptions.RealtimeException">The channel is public, the client speaks protocol 1.0.0, the channel topic is longer than 255 bytes, or the server did not store the broadcast or did not acknowledge it in time.</exception>
    /// <exception cref="ArgumentException">The payload is a <see cref="BaseBroadcast"/>, or the event name is longer than 255 bytes.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var channel = client.PrivateChannel("room");
    /// var broadcast = channel.Register<BaseBroadcast>(broadcastAck: true);
    /// await channel.Subscribe();
    /// await broadcast.SendPersistedAsync("chat", new { text = "hi" }, BroadcastPersistence.For(TimeSpan.FromHours(1)));
    /// ]]></code>
    /// </example>
    Task SendPersistedAsync(string eventName, object payload, BroadcastPersistence persistence, int timeoutMs = DefaultTimeout, CancellationToken cancellationToken = default);

    /// <summary>
    /// An internal trigger used for notifying event delegates.
    /// </summary>
    /// <param name="response"></param>
    internal void TriggerReceived(SocketResponse response);
}