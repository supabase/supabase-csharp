using System.Text.Json.Serialization;
using Supabase.Core.Attributes;

namespace Supabase.Realtime.Broadcast;

/// <summary>
/// Configures broadcast behavior for a channel: whether the client receives its own messages,
/// whether the server acknowledges sends, and whether past messages are replayed from history.
/// </summary>
public class BroadcastOptions
{
    /// <summary>
    /// Whether the client receives the broadcasts it sends.
    /// </summary>
    [JsonPropertyName("self")]
    [ImplementedCapability("realtime.subscriptions.broadcast_self")]
    public bool BroadcastSelf { get; set; } = false;

    /// <summary>
    /// Whether the server acknowledges each broadcast it receives, so a send waits for the acknowledgment.
    /// </summary>
    [JsonPropertyName("ack")]
    [ImplementedCapability("realtime.subscriptions.broadcast_ack")]
    public bool BroadcastAck { get; set; } = false;

    /// <summary>
    /// Asks the server to replay stored broadcasts when the channel joins. Needs a private channel.
    /// </summary>
    [JsonPropertyName("replay")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [ImplementedCapability("realtime.subscriptions.broadcast_replay")]
    public ReplayOptions? Replay { get; set; }

    /// <summary>
    /// replication_ready option instructs server to send a system message once the Postgres replication
    /// connection backing this channel is ready to stream changes. Left unset, the server decides.
    /// </summary>
    [JsonPropertyName("replication_ready")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? ReplicationReady { get; set; }

    /// <summary>
    /// Options for replaying events in broadcast configurations.
    /// </summary>
    public class ReplayOptions
    {
        /// <summary>
        /// Specifies the starting point in time, in milliseconds since the Unix epoch,
        /// from which events should be replayed in the broadcast configuration.
        /// </summary>
        [JsonPropertyName("since")]
        public long Since { get; set; }

        /// <summary>
        /// Specifies the maximum number of events to be replayed during broadcast.
        /// When set to null, there is no limit to the number of events replayed.
        /// </summary>
        [JsonPropertyName("limit")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Limit { get; set; }
    }

    /// <summary>
    /// Initializes broadcast options.
    /// </summary>
    /// <param name="broadcastSelf">Whether the client receives the broadcasts it sends.</param>
    /// <param name="broadcastAck">Whether the server acknowledges each broadcast it receives.</param>
    public BroadcastOptions(bool broadcastSelf = false, bool broadcastAck = false)
    {
        this.BroadcastSelf = broadcastSelf;
        this.BroadcastAck = broadcastAck;
    }
}
