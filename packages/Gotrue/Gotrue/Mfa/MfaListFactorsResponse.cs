using System;
using System.Collections.Generic;
using System.Linq;

namespace Supabase.Gotrue.Mfa;

/// <summary>
/// The signed-in user's MFA factors.
/// </summary>
public class MfaListFactorsResponse
{
    // All available factors (verified and unverified)
    /// <summary>
    /// All of the user's factors, verified and unverified.
    /// </summary>
    public List<Factor> All { get; set; } = new List<Factor>();

    // Only verified TOTP factors. (A subset of `all`.)
    /// <summary>
    /// The user's verified TOTP factors, a subset of <see cref="All" />.
    /// </summary>
    public List<Factor> Totp { get; set; } = new List<Factor>();

    /// <summary>
    /// The user's verified WebAuthn factors, a subset of <see cref="All" />.
    /// </summary>
    public IReadOnlyList<Factor> WebAuthn { get; init; } = Array.Empty<Factor>();

    internal static MfaListFactorsResponse Of(List<Factor> factors) =>
        new()
        {
            All = factors,
            Totp = Verified(factors, "totp"),
            WebAuthn = Verified(factors, "webauthn"),
        };

    private static List<Factor> Verified(List<Factor>? factors, string factorType) =>
        factors?.Where(factor => factor.FactorType == factorType && factor.Status == "verified").ToList() ?? new List<Factor>();
}