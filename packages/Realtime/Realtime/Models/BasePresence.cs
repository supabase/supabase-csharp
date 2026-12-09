using System.Text.Json.Serialization;

namespace Supabase.Realtime.Models;

/// <summary>
/// A presence of a client on a channel. Derive from it to add the state a client tracks.
/// </summary>
public class BasePresence
{
    /// <summary>
    /// The ref the server gave this presence. It tells apart presences under the same key.
    /// </summary>
    [JsonPropertyName("phx_ref")]
    public string? PhoenixRef { get; set; }

    /// <summary>
    /// The ref of the presence this one replaced, when the client updated its state.
    /// </summary>
    [JsonPropertyName("phx_ref_prev")]
    public string? PhoenixPrevRef { get; set; }

    /// <summary>
    /// The Newtonsoft.Json convention for leaving <see cref="PhoenixRef"/> out when serializing. The client's
    /// System.Text.Json options leave it out without calling this.
    /// </summary>
    /// <returns>Always <c>false</c>.</returns>
    public bool ShouldSerializePhoenixRef() => false;

    /// <summary>
    /// The Newtonsoft.Json convention for leaving <see cref="PhoenixPrevRef"/> out when serializing. The client's
    /// System.Text.Json options leave it out without calling this.
    /// </summary>
    /// <returns>Always <c>false</c>.</returns>
    public bool ShouldSerializePhoenixPrevRef() => false;
}
