using System.Text.Json.Serialization;

namespace Supabase.Realtime.Socket;

/// <summary>
/// The parameters a socket sends in the query string when it connects.
/// </summary>
public class SocketOptionsParameters
{
    /// <summary>
    /// An access token, sent as the <c>token</c> parameter.
    /// </summary>
    [JsonPropertyName("token")]
    public string? Token { get; set; }

    /// <summary>
    /// The project's API key, sent as the <c>apikey</c> parameter and as the <c>apikey</c> header of HTTP broadcasts.
    /// </summary>
    [JsonPropertyName("apikey")]
    public string? ApiKey { get; set; }
}
