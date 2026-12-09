namespace Supabase.Gotrue.Mfa;

/// <summary>
/// The factor to enroll for the signed-in user.
/// </summary>
public class MfaEnrollParams
{
    /// <summary>
    /// The kind of factor to enroll, for example <c>totp</c>.
    /// </summary>
    public string FactorType { get; set; }
    /// <summary>
    /// The issuer shown in the user's authenticator app for a TOTP factor, usually your app or domain name.
    /// </summary>
    public string? Issuer { get; set; }
    /// <summary>
    /// A name that tells the user's factors apart.
    /// </summary>
    public string? FriendlyName { get; set; }
}