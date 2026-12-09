namespace Supabase.Gotrue.Mfa;

/// <summary>
/// The authenticator assurance level of a session, read from the access token's <c>aal</c> claim.
/// </summary>
public enum AuthenticatorAssuranceLevel
{
    /// <summary>
    /// The user signed in with one factor, such as a password, a magic link or OAuth.
    /// </summary>
    aal1,
    /// <summary>
    /// The user also verified a second factor, such as a TOTP code.
    /// </summary>
    aal2
}