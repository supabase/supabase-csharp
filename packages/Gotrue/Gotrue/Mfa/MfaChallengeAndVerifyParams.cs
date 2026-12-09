namespace Supabase.Gotrue.Mfa;

/// <summary>
/// The factor and code for creating a challenge and verifying it in one step.
/// </summary>
public class MfaChallengeAndVerifyParams
{
    /// <summary>
    /// The id of the factor to challenge, as returned by enrollment.
    /// </summary>
    public string FactorId { get; set; }
    /// <summary>
    /// The code the user read from the factor, such as their authenticator app.
    /// </summary>
    public string Code { get; set; }
}