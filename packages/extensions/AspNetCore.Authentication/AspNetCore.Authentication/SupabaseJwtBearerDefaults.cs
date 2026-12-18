using System;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Supabase.AspNetCore.Authentication;

internal static class SupabaseJwtBearerDefaults
{
    private const string AuthPath = "/auth/v1";
    private static readonly string[] SignedInUserAudiences = { "authenticated" };
    private static readonly TimeSpan SigningKeysCacheLifetime = TimeSpan.FromMinutes(10);

    internal static void Apply(JwtBearerOptions jwtBearer, SupabaseJwtBearerOptions options)
    {
        var projectUrl = new Uri(options.Url);
        jwtBearer.Authority = AuthServerUrl(options.Url);
        jwtBearer.RequireHttpsMetadata = !projectUrl.IsLoopback;
        jwtBearer.AutomaticRefreshInterval = SigningKeysCacheLifetime;
        jwtBearer.MapInboundClaims = false;
        // Stryker disable once Statement,Assignment : .NET 10 creates Events itself, so only the .NET 8 run of the events test can tell
        jwtBearer.Events ??= new JwtBearerEvents();
        UseSupabaseClaims(jwtBearer.TokenValidationParameters, options);
    }

    internal static string AuthServerUrl(string projectUrl) => projectUrl.TrimEnd('/') + AuthPath;

    private static void UseSupabaseClaims(TokenValidationParameters validation, SupabaseJwtBearerOptions options)
    {
        validation.ValidAudiences = options.Audiences.Count == 0 ? SignedInUserAudiences : options.Audiences;
        validation.NameClaimType = SupabaseClaimNames.Subject;
        validation.RoleClaimType = SupabaseClaimNames.Role;
    }
}
