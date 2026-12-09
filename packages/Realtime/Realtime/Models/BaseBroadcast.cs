using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Supabase.Realtime.Models;

/// <summary>
/// A received broadcast whose payload is read into <typeparamref name="T"/>.
/// </summary>
/// <typeparam name="T">The model the payload is read into.</typeparam>
public class BaseBroadcast<T> : BaseBroadcast where T : class
{
    /// <summary>
    /// The payload, read into <typeparamref name="T"/>.
    /// </summary>
    [JsonPropertyName("payload")]
    public new T? Payload { get; set; }
}

/// <summary>
/// A received broadcast. Derive from it, or from <see cref="BaseBroadcast{T}"/>, to read the payload into a model.
/// </summary>
public class BaseBroadcast
{
    /// <summary>
    /// The broadcast's event name.
    /// </summary>
    [JsonPropertyName("event")]
    public string? Event { get; set; }

    /// <summary>
    /// The JSON payload.
    /// </summary>
    [JsonPropertyName("payload")]
    public Dictionary<string, object>? Payload { get; set; }

    /// <summary>
    /// Additional metadata associated with a broadcast event. Populated by the server when a
    /// message is replayed from history on a private channel; otherwise absent.
    /// </summary>
    [JsonPropertyName("meta")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BroadcastMeta? Meta { get; set; }

    /// <summary>
    /// The payload of a broadcast that was sent as bytes, received on a client that speaks
    /// <see cref="ProtocolVersion.V2"/>. Null for a broadcast with a JSON payload.
    /// </summary>
    [JsonIgnore]
    public byte[]? BinaryPayload { get; internal set; }
}

/// <summary>
/// Server-supplied metadata attached to a broadcast event, present when the message was replayed
/// from history on a private channel.
/// </summary>
public class BroadcastMeta
{
    /// <summary>
    /// The unique identifier the server assigned to the broadcast message.
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    /// <summary>
    /// Whether this event was replayed from history rather than received live.
    /// </summary>
    [JsonPropertyName("replayed")]
    public bool Replayed { get; set; }
}
