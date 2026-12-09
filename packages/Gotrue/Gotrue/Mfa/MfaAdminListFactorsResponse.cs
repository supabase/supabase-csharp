using System.Collections.Generic;

namespace Supabase.Gotrue.Mfa;

/// <summary>
/// The MFA factors of a user, as listed by an admin.
/// </summary>
public class MfaAdminListFactorsResponse
{
    /// <summary>
    /// The user's factors, verified and unverified.
    /// </summary>
    public List<Factor> Factors { get; set; } = new List<Factor>();
}
