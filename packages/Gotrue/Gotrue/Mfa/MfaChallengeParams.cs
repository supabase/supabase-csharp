namespace Supabase.Gotrue.Mfa;

/// <summary>
/// Identifies the MFA factor to challenge.
/// </summary>
public class MfaChallengeParams
{
    // Id of the factor to be challenged. Returned in enroll().
    /// <summary>
    /// The id of the factor to challenge, as returned by enrollment.
    /// </summary>
    public string FactorId { get; set; }
}