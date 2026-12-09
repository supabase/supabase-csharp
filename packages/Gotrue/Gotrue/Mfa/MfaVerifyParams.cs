namespace Supabase.Gotrue.Mfa;

/// <summary>
/// The factor, challenge and code for verifying an MFA challenge.
/// </summary>
public class MfaVerifyParams
{
    // ID of the factor being verified. Returned in enroll()
    /// <summary>
    /// The id of the factor being verified, as returned by enrollment.
    /// </summary>
    public string FactorId { get; set; }

    // ID of the challenge being verified. Returned in challenge()
    /// <summary>
    /// The id of the challenge being verified, as returned by <see cref="MfaChallengeResponse.Id" />.
    /// </summary>
    public string ChallengeId { get; set; }

    // Verification code provided by the user
    /// <summary>
    /// The code the user read from the factor, such as their authenticator app.
    /// </summary>
    public string Code { get; set; }
}