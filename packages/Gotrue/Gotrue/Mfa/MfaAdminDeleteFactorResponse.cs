using System.Text.Json.Serialization;

namespace Supabase.Gotrue.Mfa;

/// <summary>
/// The result of an admin deleting an MFA factor.
/// </summary>
public class MfaAdminDeleteFactorResponse
{
    // Id of the factor that was successfully deleted
    /// <summary>
    /// The id of the deleted factor.
    /// </summary>
    [JsonPropertyName("id")]
    public string Id { get; set; }
}