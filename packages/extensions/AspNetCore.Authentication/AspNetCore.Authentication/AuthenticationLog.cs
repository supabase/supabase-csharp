using System;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Supabase.AspNetCore.Authentication;

internal static class AuthenticationLog
{
    internal const string Category = "Supabase.AspNetCore.Authentication";

    private static readonly Action<ILogger, Exception?> Expired = DefineRejection(1, "TokenExpired",
        "Supabase access token rejected: it has expired. The client should refresh its session and retry.");

    private static readonly Action<ILogger, Exception?> WrongIssuer = DefineRejection(2, "TokenIssuerRejected",
        "Supabase access token rejected: it was not issued by the Auth server of the configured project.");

    private static readonly Action<ILogger, Exception?> WrongAudience = DefineRejection(3, "TokenAudienceRejected",
        "Supabase access token rejected: its audience is not one of SupabaseJwtBearerOptions.Audiences. API keys carry no audience and are never accepted as user tokens.");

    private static readonly Action<ILogger, Exception?> BadSignature = DefineRejection(4, "TokenSignatureInvalid",
        "Supabase access token rejected: its signature is invalid.");

    private static readonly Action<ILogger, Exception?> Malformed = DefineRejection(5, "TokenMalformed",
        "Supabase access token rejected: the bearer value is not a JWT.");

    private static readonly Action<ILogger, string, Exception?> Other =
        LoggerMessage.Define<string>(LogLevel.Information, new EventId(6, "TokenRejected"), "Supabase access token rejected: {ErrorType}.");

    private static readonly Action<ILogger, int, Exception?> RejectedByAuthServer =
        LoggerMessage.Define<int>(LogLevel.Information, new EventId(7, "TokenRejectedByAuthServer"),
            "Supabase access token rejected: the project's Auth server answered {StatusCode} when asked to verify it. If it rejects every such token, check SupabaseJwtBearerOptions.PublishableKey.");

    private static readonly Action<ILogger, Exception?> AuthServerUnreachable =
        LoggerMessage.Define(LogLevel.Warning, new EventId(8, "AuthServerUnreachable"),
            "Supabase access token rejected: the project's Auth server could not be reached to verify it.");

    internal static void TokenRejected(this ILogger logger, Exception failure)
    {
        if (failure is AuthServerRejectedTokenException authServerRejection)
            WriteAuthServerRejection(logger, authServerRejection);
        else
            TryWrite(logger, LogLevel.Information, () => WriteRejection(logger, failure));
    }

    private static void WriteAuthServerRejection(ILogger logger, AuthServerRejectedTokenException rejection)
    {
        if (rejection.StatusCode is { } statusCode)
            TryWrite(logger, LogLevel.Information, () => RejectedByAuthServer(logger, (int) statusCode, null));
        else
            TryWrite(logger, LogLevel.Warning, () => AuthServerUnreachable(logger, rejection.InnerException));
    }

    private static void WriteRejection(ILogger logger, Exception failure)
    {
        var rejection = RejectionFor(failure);
        if (rejection is null)
            Other(logger, failure.GetType().Name, null);
        else
            rejection(logger, null);
    }

    private static Action<ILogger, Exception?>? RejectionFor(Exception failure) =>
        failure switch
        {
            SecurityTokenExpiredException => Expired,
            SecurityTokenInvalidIssuerException => WrongIssuer,
            SecurityTokenInvalidAudienceException => WrongAudience,
            SecurityTokenInvalidSignatureException => BadSignature,
            SecurityTokenMalformedException => Malformed,
            _ => null,
        };

    private static Action<ILogger, Exception?> DefineRejection(int id, string name, string message) =>
        LoggerMessage.Define(LogLevel.Information, new EventId(id, name), message);

    private static void TryWrite(ILogger logger, LogLevel level, Action write)
    {
        try
        {
            if (logger.IsEnabled(level))
                write();
        }
        catch (Exception)
        {
        }
    }
}
