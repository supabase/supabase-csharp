using System.Text.Json;
using System.Text.Json.Serialization;
using Supabase.Realtime.Interfaces;
using static Supabase.Realtime.Constants;

namespace Supabase.Realtime.Socket;

/// <summary>
/// A message received from the Realtime server, with its payload read into <typeparamref name="T"/>.
/// </summary>
/// <typeparam name="T">The type the payload is read into.</typeparam>
public class SocketResponse<T> : SocketResponse where T : class
{
    /// <summary>
    /// Parameterless constructor used by System.Text.Json when deserializing.
    /// </summary>
    public SocketResponse() { }

    /// <inheritdoc />
    public SocketResponse(JsonSerializerOptions serializerSettings) : base(serializerSettings)
    { }

    /// <summary>
    /// The payload, read into <typeparamref name="T"/>.
    /// </summary>
    [JsonPropertyName("payload")]
    public new T? Payload { get; set; }
}

/// <summary>
/// A message received from the Realtime server.
/// </summary>
public class SocketResponse : IRealtimeSocketResponse
{
    internal JsonSerializerOptions? SerializerSettings;

    /// <summary>
    /// Parameterless constructor used by System.Text.Json when deserializing. Callers set
    /// <see cref="SerializerSettings"/> afterward so the typed payload can be re-parsed.
    /// </summary>
    public SocketResponse() { }

    /// <summary>
    /// Initializes a message that reads its typed payload with <paramref name="serializerSettings"/>.
    /// </summary>
    /// <param name="serializerSettings">The JSON serializer options the typed payload is read with.</param>
    public SocketResponse(JsonSerializerOptions serializerSettings) => this.SerializerSettings = serializerSettings;

    /// <inheritdoc />
    [JsonPropertyName("topic")]
    public string? Topic { get; set; }

    /// <inheritdoc />
    [JsonPropertyName("event")]
    public string? _event { get; set; }

    /// <inheritdoc />
    [JsonIgnore]
    public EventType Event
    {
        get
        {
            return this._event switch
            {
                ChannelEventPresenceState => EventType.PresenceState,
                ChannelEventPresenceDiff => EventType.PresenceDiff,
                ChannelEventBroadcast => EventType.Broadcast,
                ChannelEventPostgresChanges => EventType.PostgresChanges,
                ChannelEventSystem => EventType.System,
                ChannelEventReply => EventType.PostgresChanges,
                _ => this.Payload?.Type ?? EventType.Unknown
            };
        }
    }

    /// <inheritdoc />
    [JsonPropertyName("payload")]
    public SocketResponsePayload? Payload { get; set; }

    /// <inheritdoc />
    [JsonPropertyName("ref")]
    public string? Ref { get; set; }

    /// <summary>
    /// The raw JSON string of the received data.
    /// </summary>
    [JsonIgnore]
    internal string? Json { get; set; }

    /// <summary>
    /// The bytes of a received broadcast whose payload is not JSON.
    /// </summary>
    [JsonIgnore]
    internal byte[]? BinaryPayload { get; set; }
}
