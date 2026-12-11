using System;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Supabase.AspNetCore.Authentication;

internal static class SupabaseJwtBearerDefaults
{
    private const string AuthPath = "/auth/v1";
    private static readonly string[] SignedInUserAudiences = { "authenticated" };
    private static readonly TimeSpan SigningKeysCacheLifetime = TimeSpan.FromMinutes(10);

    internal static void Apply(JwtBearerOptions jwtBearer, IOptions<SupabaseJwtBearerOptions> supabase, ILoggerFactory loggerFactory)
    {
        var options = supabase.Value;
        var projectUrl = new Uri(options.Url);
        jwtBearer.Authority = AuthServerUrl(options.Url);
        jwtBearer.RequireHttpsMetadata = !projectUrl.IsLoopback;
        jwtBearer.AutomaticRefreshInterval = SigningKeysCacheLifetime;
        jwtBearer.MapInboundClaims = false;
        UseSupabaseClaims(jwtBearer.TokenValidationParameters, options);
        if (options.LegacyJwtSecret is { } legacyJwtSecret)
            AcceptLegacyJwtSecret(jwtBearer.TokenValidationParameters, legacyJwtSecret, loggerFactory.CreateLogger(AuthenticationLog.Category));
    }

    internal static void LogRejections(JwtBearerOptions jwtBearer, ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger(AuthenticationLog.Category);
        var events = jwtBearer.Events ??= new JwtBearerEvents();
        var callersHandler = events.OnAuthenticationFailed;
        events.OnAuthenticationFailed = context =>
        {
            logger.TokenRejected(context.Exception);
            return callersHandler(context);
        };
    }

    private static string AuthServerUrl(string projectUrl) => projectUrl.TrimEnd('/') + AuthPath;

    private static void UseSupabaseClaims(TokenValidationParameters validation, SupabaseJwtBearerOptions options)
    {
        validation.ValidAudiences = options.Audiences.Length == 0 ? SignedInUserAudiences : options.Audiences;
        validation.NameClaimType = SupabaseClaimNames.Subject;
        validation.RoleClaimType = SupabaseClaimNames.Role;
    }

    private static void AcceptLegacyJwtSecret(TokenValidationParameters validation, string legacyJwtSecret, ILogger logger)
    {
        validation.IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(legacyJwtSecret));
        logger.LegacyJwtSecretInUse();
    }
}
