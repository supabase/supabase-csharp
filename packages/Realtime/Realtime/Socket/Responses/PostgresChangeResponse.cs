using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Supabase.Realtime.Socket.Responses;

/// <summary>
/// The response in the server's reply to a join.
/// </summary>
public class PostgresChangeResponse
{
    /// <summary>
    /// The postgres_changes listeners the server set up, with the ids it gave them.
    /// </summary>
    [JsonPropertyName("postgres_changes")]
    public List<PhoenixPostgresChangeResponse> Change { get; set; }

    [JsonInclude]
    [JsonPropertyName("reason")]
    internal string? Reason { get; set; }
}
