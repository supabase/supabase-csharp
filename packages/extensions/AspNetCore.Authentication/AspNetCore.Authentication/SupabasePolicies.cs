using Microsoft.AspNetCore.Authorization;

namespace Supabase.AspNetCore.Authentication;

/// <summary>
/// Names of the authorization policies <c>AddSupabaseJwtBearer</c> registers, for <c>RequireAuthorization(...)</c> or
/// <c>[Authorize(Policy = ...)]</c>.
/// </summary>
/// <example>
/// <code><![CDATA[
/// app.MapPost("/checkout", Checkout).RequireAuthorization(SupabasePolicies.NonAnonymousUser);
/// app.MapDelete("/account", DeleteAccount).RequireAuthorization(SupabasePolicies.Mfa);
/// ]]></code>
/// </example>
public static class SupabasePolicies
{
    /// <summary>
    /// A signed-in user who did not sign in anonymously. Anonymous users hold valid access tokens, so a plain
    /// <c>RequireAuthorization()</c> lets them through; this policy does not.
    /// </summary>
    public const string NonAnonymousUser = "Supabase.NonAnonymousUser";

    /// <summary>
    /// A signed-in user who completed multi-factor authentication in this session: the token's assurance level
    /// (<c>aal</c>) is <c>aal2</c> or higher.
    /// </summary>
    public const string Mfa = "Supabase.Mfa";

    internal static void AddTo(AuthorizationOptions options)
    {
        options.AddPolicy(NonAnonymousUser, policy => policy.RequireNonAnonymousUser());
        options.AddPolicy(Mfa, policy => policy.RequireMfa());
    }
}
