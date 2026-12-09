namespace Supabase.Gotrue.Mfa;

/// <summary>
/// Identifies the user whose MFA factors an admin lists.
/// </summary>
public class MfaAdminListFactorsParams
{
    // Id of the user
    /// <summary>
    /// The user's id.
    /// </summary>
    public string UserId { get; set; }
}