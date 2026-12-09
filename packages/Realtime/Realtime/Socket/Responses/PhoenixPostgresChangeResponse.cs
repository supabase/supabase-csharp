using System.Text.Json.Serialization;

namespace Supabase.Realtime.Socket.Responses;

/// <summary>
/// A postgres_changes listener as the server confirmed it in its reply to a join.
/// </summary>
public class PhoenixPostgresChangeResponse
{
    /// <summary>
    /// The id the server gave the listener. Each change carries the ids of the listeners it matches.
    /// </summary>
    [JsonPropertyName("id")]
    public int? Id { get; set; }

    /// <summary>
    /// The change type the listener receives: <c>INSERT</c>, <c>UPDATE</c>, <c>DELETE</c> or <c>*</c>.
    /// </summary>
    [JsonPropertyName("event")]
    public string? EventName { get; set; }

    /// <summary>
    /// The listener's row filter, or null when it has none.
    /// </summary>
    [JsonPropertyName("filter")]
    public string? Filter { get; set; }

    /// <summary>
    /// The Postgres schema the listener watches.
    /// </summary>
    [JsonPropertyName("schema")]
    public string? Schema { get; set; }

    /// <summary>
    /// The table the listener watches, or null for every table in the schema.
    /// </summary>
    [JsonPropertyName("table")]
    public string? Table { get; set; }
}
