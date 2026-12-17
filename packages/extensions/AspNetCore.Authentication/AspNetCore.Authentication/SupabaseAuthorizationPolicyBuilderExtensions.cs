using System;
using Microsoft.AspNetCore.Authorization;

namespace Supabase.AspNetCore.Authentication;

/// <summary>
/// Supabase requirements for building your own authorization policies. The ready-made ones are in <see cref="SupabasePolicies"/>.
/// </summary>
/// <example>
/// <code><![CDATA[
/// builder.Services.AddAuthorization(options => options.AddPolicy("Admin", policy => policy
///     .RequireMfa()
///     .RequireAssertion(context => context.User.GetAppMetadata<AppMetadata>()?.Admin == true)));
/// ]]></code>
/// </example>
public static class SupabaseAuthorizationPolicyBuilderExtensions
{
    private static readonly string[] MultiFactorAssuranceLevels = { "aal2", "aal3" };

    /// <summary>
    /// Requires a signed-in user who did not sign in anonymously.
    /// </summary>
    /// <param name="builder">The policy being built.</param>
    /// <returns>The same <paramref name="builder"/>, so calls can be chained.</returns>
    public static AuthorizationPolicyBuilder RequireNonAnonymousUser(this AuthorizationPolicyBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.RequireAuthenticatedUser().RequireAssertion(context => !context.User.IsAnonymousSupabaseUser());
    }

    /// <summary>
    /// Requires a signed-in user who completed multi-factor authentication in this session: the token's assurance
    /// level (<c>aal</c>) is <c>aal2</c> or higher.
    /// </summary>
    /// <param name="builder">The policy being built.</param>
    /// <returns>The same <paramref name="builder"/>, so calls can be chained.</returns>
    public static AuthorizationPolicyBuilder RequireMfa(this AuthorizationPolicyBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.RequireAuthenticatedUser().RequireClaim(SupabaseClaimNames.AuthenticatorAssuranceLevel, MultiFactorAssuranceLevels);
    }
}
