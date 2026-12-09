using System.Text.Json.Serialization;

namespace Supabase.Gotrue.Mfa;

/// <summary>
/// A newly enrolled MFA factor, unverified until the user completes a challenge with it.
/// </summary>
public class MfaEnrollResponse
{
    // ID of the factor that was just enrolled (in an unverified state).
    /// <summary>
    /// The id of the enrolled factor.
    /// </summary>
    [JsonPropertyName("id")]
    public string Id { get; set; }

    // Type of MFA factor. Only `totp` supported for now.
    /// <summary>
    /// The kind of factor, for example <c>totp</c>.
    /// </summary>
    [JsonPropertyName("type")]
    public string Type { get; set; }

    // TOTP enrollment information.
    /// <summary>
    /// The QR code, secret and URI to set up a TOTP factor in an authenticator app.
    /// </summary>
    [JsonPropertyName("totp")]
    public TOTP Totp { get; set; }

    // Friendly name of the factor, useful for distinguishing between factors
    /// <summary>
    /// The name given to the factor, if any.
    /// </summary>
    [JsonPropertyName("friendly_name")]
    public string FriendlyName { get; set; }
}
