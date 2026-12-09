using System.Text.Json.Serialization;

namespace Supabase.Gotrue.Mfa;

/// <summary>
/// A challenge created for an MFA factor, to verify with a code.
/// </summary>
public class MfaChallengeResponse
{
    // ID of the newly created challenge.
    /// <summary>
    /// The challenge's id, passed to verification as <see cref="MfaVerifyParams.ChallengeId" />.
    /// </summary>
    [JsonPropertyName("id")]
    public string Id { get; set; }

    /// <summary>
    /// When the challenge expires, in seconds since the Unix epoch.
    /// </summary>
    [JsonPropertyName("expires_at")]
    public long ExpiresAt { get; set; }
}
