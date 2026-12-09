using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using Supabase.Realtime.Models;
using Supabase.Realtime.Socket;

namespace Supabase.Realtime.Presence;

/// <summary>
/// A <c>presence_diff</c> message: the presences that joined and left since the last state.
/// </summary>
/// <typeparam name="TPresence">The model presences are read into.</typeparam>
public class RealtimePresenceDiff<TPresence> : SocketResponse<PresenceDiffPayload<TPresence>> where TPresence : BasePresence
{
    /// <summary>Parameterless constructor used by System.Text.Json when deserializing.</summary>
    public RealtimePresenceDiff() { }

    /// <inheritdoc />
    public RealtimePresenceDiff(JsonSerializerOptions serializerSettings) : base(serializerSettings)
    { }
}

/// <summary>
/// The payload of a <c>presence_diff</c> message.
/// </summary>
/// <typeparam name="TPresence">The model presences are read into.</typeparam>
public class PresenceDiffPayload<TPresence> where TPresence : BasePresence
{
    /// <summary>
    /// The presences that joined, keyed by presence key.
    /// </summary>
    [JsonPropertyName("joins")]
    public Dictionary<string, PresenceDiffPayloadMeta<TPresence>>? Joins { get; set; }

    /// <summary>
    /// The presences that left, keyed by presence key.
    /// </summary>
    [JsonPropertyName("leaves")]
    public Dictionary<string, PresenceDiffPayloadMeta<TPresence>>? Leaves { get; set; }
}

/// <summary>
/// The presences under one key in a <c>presence_diff</c> message.
/// </summary>
/// <typeparam name="TPresence">The model presences are read into.</typeparam>
public class PresenceDiffPayloadMeta<TPresence> where TPresence : BasePresence
{
    /// <summary>
    /// The presences that joined or left under the key.
    /// </summary>
    [JsonPropertyName("metas")]
    public List<TPresence>? Metas { get; set; }
}
