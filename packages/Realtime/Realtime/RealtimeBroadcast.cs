using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Attributes;
using Supabase.Realtime.Broadcast;
using Supabase.Realtime.Exceptions;
using Supabase.Realtime.Interfaces;
using Supabase.Realtime.Models;
using Supabase.Realtime.Socket;
using static Supabase.Realtime.Constants;

namespace Supabase.Realtime;

/// <summary>
/// Represents a realtime broadcast client.
/// 
/// Broadcast follows the publish-subscribe pattern where a client publishes messages to a channel with a unique identifier.
/// Other clients can elect to receive the message in real-time by subscribing to the channel with the same unique identifier. If these clients are online and subscribed then they will receive the message.
///
/// Broadcast works by connecting your client to the nearest Realtime server, which will communicate with other servers to relay messages to other clients.
/// A common use-case is sharing a user's cursor position with other clients in an online game.
/// </summary>
/// <typeparam name="TBroadcastModel">A model representing expected payload.</typeparam>
[ImplementedCapability("realtime.subscriptions.broadcast", "Typed broadcast payloads via generics; better-typed than JS on('broadcast', ...).")]
public class RealtimeBroadcast<TBroadcastModel> : IRealtimeBroadcast where TBroadcastModel : BaseBroadcast
{
    private readonly RealtimeChannel channel;
    private readonly JsonSerializerOptions serializerSettings;

    private SocketResponse? lastSocketResponse;

    private readonly HandlerCollection<IRealtimeBroadcast.BroadcastEventHandler> broadcastEventHandlers = new();

    /// <summary>
    /// Reads the last broadcast the channel received into <typeparamref name="TBroadcastModel"/>.
    /// </summary>
    /// <returns>The last received broadcast, or null when none was received or it could not be read.</returns>
    public TBroadcastModel? Current()
    {
        if (this.lastSocketResponse is not { } response) return null;

        var obj = JsonSerializer.Deserialize<SocketResponse<TBroadcastModel>>(response.Json!,
            this.serializerSettings);

        if (obj == null || obj.Payload == null) return null;

        obj.Payload.BinaryPayload = response.BinaryPayload;
        return obj.Payload;
    }

    /// <summary>
    /// Initializes a broadcast helper for <paramref name="channel"/>. Prefer <see cref="RealtimeChannel.Register{TBroadcastResponse}(BroadcastOptions)"/>,
    /// which also routes the channel's broadcasts to the helper.
    /// </summary>
    /// <param name="channel">The channel the helper sends and receives broadcasts on.</param>
    /// <param name="options">The broadcast options. Not read by the helper: the channel sends them when it joins.</param>
    /// <param name="serializerSettings">The JSON serializer options received broadcasts are read with.</param>
    public RealtimeBroadcast(RealtimeChannel channel, BroadcastOptions options,
        JsonSerializerOptions serializerSettings)
    {
        this.channel = channel;
        this.serializerSettings = serializerSettings;
    }

    /// <inheritdoc />
    public void AddBroadcastEventHandler(IRealtimeBroadcast.BroadcastEventHandler broadcastEventHandler) => this.broadcastEventHandlers.Add(broadcastEventHandler);

    /// <inheritdoc />
    public void RemoveBroadcastEventHandler(IRealtimeBroadcast.BroadcastEventHandler broadcastEventHandler) => this.broadcastEventHandlers.Remove(broadcastEventHandler);

    /// <inheritdoc />
    public void ClearBroadcastEventHandlers() =>
        this.broadcastEventHandlers.Clear();

    private void NotifyBroadcastEventHandlers()
    {
        foreach (var handler in this.broadcastEventHandlers.Snapshot())
            handler.Invoke(this, this.Current());
    }

    /// <summary>
    /// Stores <paramref name="response"/> as the last broadcast and calls the broadcast handlers. The
    /// <see cref="RealtimeChannel"/> calls it for each broadcast it receives.
    /// </summary>
    /// <param name="response">The broadcast message.</param>
    /// <exception cref="ArgumentException"><paramref name="response"/> is null or carries no JSON.</exception>
    public void TriggerReceived(SocketResponse response)
    {
        if (response == null || response.Json == null)
            throw new ArgumentException(
                $"Expected parsable JSON response, instead received: `{JsonSerializer.Serialize(response, this.serializerSettings)}`");

        this.lastSocketResponse = response;
        this.NotifyBroadcastEventHandlers();
    }

    /// <inheritdoc />
    public Task<bool> Send(string? broadcastEventName, object payload, int timeoutMs = 10000)
    {
        if (payload is BaseBroadcast baseBroadcast && string.IsNullOrEmpty(baseBroadcast.Event))
            baseBroadcast.Event = broadcastEventName;

        return this.channel.Send(ChannelEventName.Broadcast, broadcastEventName, payload, timeoutMs);
    }

    /// <inheritdoc />
    public async Task SendBinary(string broadcastEventName, byte[] payload, int timeoutMs = DefaultTimeout)
    {
        if (!this.channel.Options.ClientOptions.IsProtocolVersionV2())
            throw new RealtimeException("A broadcast of bytes needs ClientOptions.ProtocolVersion set to V2.");
        if (payload == null)
            throw new ArgumentNullException(nameof(payload));
        if (!WireFrame.Fits(broadcastEventName))
            throw new ArgumentException("The event name of a broadcast of bytes must fit in 255 bytes.", nameof(broadcastEventName));
        if (!WireFrame.Fits(this.channel.Topic))
            throw new RealtimeException("The topic of a broadcast of bytes must fit in 255 bytes.");

        if (!await this.channel.Send(ChannelEventName.Broadcast, null, new BinaryBroadcast(broadcastEventName, (byte[]) payload.Clone()), timeoutMs).ConfigureAwait(false))
            throw new RealtimeException("The server rejected the broadcast of bytes.");
    }

    /// <inheritdoc />
    [ImplementedCapability("realtime.channel.broadcast_persist")]
    public async Task SendPersistedAsync(string eventName, object payload, BroadcastPersistence persistence, int timeoutMs = DefaultTimeout, CancellationToken cancellationToken = default)
    {
        this.channel.EnsureCanPersist(persistence);
        if (payload is BaseBroadcast)
            throw new ArgumentException("A persisted broadcast takes the payload itself, not a BaseBroadcast.", nameof(payload));
        if (!this.channel.Options.ClientOptions.IsProtocolVersionV2())
            throw new RealtimeException("A persisted broadcast needs ClientOptions.ProtocolVersion set to V2.");
        if (!WireFrame.Fits(eventName))
            throw new ArgumentException("The event name of a persisted broadcast must fit in 255 bytes.", nameof(eventName));
        if (!WireFrame.Fits(this.channel.Topic))
            throw new RealtimeException("The topic of a persisted broadcast must fit in 255 bytes.");
        cancellationToken.ThrowIfCancellationRequested();

        var reply = await this.channel.SendForReply(ChannelEventName.Broadcast, null, this.PersistedBroadcast(eventName, payload, persistence), timeoutMs, cancellationToken).ConfigureAwait(false);
        if (reply != null && reply.Payload?.Status != PhoenixStatusOk)
            throw NotStored(reply);
    }

    private BinaryBroadcast PersistedBroadcast(string eventName, object payload, BroadcastPersistence persistence) =>
        payload is byte[] bytes
            ? new BinaryBroadcast(eventName, (byte[]) bytes.Clone(), metadata: persistence.Metadata)
            : new BinaryBroadcast(eventName, JsonSerializer.SerializeToUtf8Bytes(payload, this.serializerSettings), isJson: true, persistence.Metadata);

    private static RealtimeException NotStored(SocketResponse reply)
    {
        var code = reply.Payload?.Response is Dictionary<string, object> body && body.TryGetValue("error", out var error) ? error as string : null;
        return new RealtimeException($"The server did not store the broadcast ({code}).") { Reason = FailureHint.Parse(code) };
    }
}
