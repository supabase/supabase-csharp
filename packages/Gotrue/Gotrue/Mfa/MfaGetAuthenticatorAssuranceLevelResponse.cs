namespace Supabase.Gotrue.Mfa;

/// <summary>
/// The session's current assurance level and the level the user can reach with their verified factors.
/// </summary>
public class MfaGetAuthenticatorAssuranceLevelResponse
{
    /// <summary>
    /// The level of the current session, from the access token's <c>aal</c> claim. Null when the claim is missing or unknown.
    /// </summary>
    public AuthenticatorAssuranceLevel? CurrentLevel { get; set; }
    /// <summary>
    /// <see cref="AuthenticatorAssuranceLevel.aal2" /> when the user has a verified factor, otherwise <see cref="CurrentLevel" />.
    /// </summary>
    public AuthenticatorAssuranceLevel? NextLevel { get; set; }
    /// <summary>
    /// The methods the user signed in with in the current session, from the access token's <c>amr</c> claim.
    /// </summary>
    public AmrEntry[] CurrentAuthenticationMethods { get; set; }
}