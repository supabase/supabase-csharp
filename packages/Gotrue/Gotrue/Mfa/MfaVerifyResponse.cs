using System.Text.Json.Serialization;

namespace Supabase.Gotrue.Mfa;

/// <summary>
/// The session issued when an MFA challenge is verified, at the aal2 level.
/// </summary>
public class MfaVerifyResponse
{
    // New access token (JWT) after successful verification
    /// <summary>
    /// The new access token (JWT).
    /// </summary>
    [JsonPropertyName("access_token")]
    public string AccessToken { get; set; }

    //  Type of token, typically `Bearer`
    /// <summary>
    /// The type of the access token, usually <c>bearer</c>.
    /// </summary>
    [JsonPropertyName("token_type")]
    public string TokenType { get; set; }

    // Number of seconds in which the access token will expire
    /// <summary>
    /// The number of seconds until the access token expires.
    /// </summary>
    [JsonPropertyName("expires_in")]
    public int ExpiresIn { get; set; }

    // Refresh token you can use to obtain new access tokens when expired
    /// <summary>
    /// The refresh token for getting new access tokens.
    /// </summary>
    [JsonPropertyName("refresh_token")]
    public string RefreshToken { get; set; }

    // Updated user profile
    /// <summary>
    /// The signed-in user.
    /// </summary>
    [JsonPropertyName("user")]
    public User User { get; set; }
}
