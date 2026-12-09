using System.Text.Json.Serialization;

namespace Supabase.Gotrue.Mfa;

/// <summary>
/// The result of removing an MFA factor.
/// </summary>
public class MfaUnenrollResponse
{
    /// <summary>
    /// The id of the removed factor.
    /// </summary>
    [JsonPropertyName("id")]
    public string Id { get; set; }
}
