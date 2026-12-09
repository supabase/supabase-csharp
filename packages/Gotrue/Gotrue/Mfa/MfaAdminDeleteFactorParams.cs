namespace Supabase.Gotrue.Mfa;

/// <summary>
/// Identifies the MFA factor an admin deletes.
/// </summary>
public class MfaAdminDeleteFactorParams
{
    // Id of the MFA factor to delete
    /// <summary>
    /// The id of the factor to delete.
    /// </summary>
    public string Id { get; set; }

    // Id of the user whose factor is being deleted
    /// <summary>
    /// The id of the user who owns the factor.
    /// </summary>
    public string UserId { get; set; }
}