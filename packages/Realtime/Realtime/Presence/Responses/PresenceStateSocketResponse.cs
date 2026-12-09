using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using Supabase.Realtime.Models;
using Supabase.Realtime.Socket;

namespace Supabase.Realtime.Presence.Responses;

/// <summary>
/// A <c>presence_state</c> message: the full presence state of the channel, keyed by presence key.
/// </summary>
/// <typeparam name="TPresence">The model presences are read into.</typeparam>
public class PresenceStateSocketResponse<TPresence> : SocketResponse<Dictionary<string, PresenceStatePayload<TPresence>>>
    where TPresence : BasePresence
{
    /// <summary>Parameterless constructor used by System.Text.Json when deserializing.</summary>
    public PresenceStateSocketResponse() { }

    /// <inheritdoc />
    public PresenceStateSocketResponse(JsonSerializerOptions serializerSettings) : base(serializerSettings) { }
}

/// <summary>
/// The presences under one key in a <c>presence_state</c> message.
/// </summary>
/// <typeparam name="TPresence">The model presences are read into.</typeparam>
public class PresenceStatePayload<TPresence> where TPresence : BasePresence
{
    /// <summary>
    /// The presences under the key.
    /// </summary>
    [JsonPropertyName("metas")]
    public List<TPresence>? Metas { get; set; }
}
