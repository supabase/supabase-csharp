using System.Text.Json.Serialization;

namespace Supabase.Realtime.Socket.Responses;

/// <summary>
/// The payload of the server's reply to a join.
/// </summary>
public class PhoenixResponse
{
    /// <summary>
    /// The response, which lists the postgres_changes listeners the server set up.
    /// </summary>
    [JsonPropertyName("response")]
    public PostgresChangeResponse? Response;

    /// <summary>
    /// <c>ok</c> when the server accepted the join, <c>error</c> when it rejected it.
    /// </summary>
    [JsonPropertyName("status")]
    public string? Status;
}
