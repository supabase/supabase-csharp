using System.Net.Http;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Logging;

namespace Supabase.AspNetCore.Authentication;

internal static class SupabaseJwtBearerEvents
{
    internal const string AuthServerClientName = "Supabase.AspNetCore.Authentication";

    internal static void Attach(JwtBearerOptions jwtBearer, SupabaseJwtBearerOptions options, ILoggerFactory loggerFactory, IHttpClientFactory httpClients)
    {
        var logger = loggerFactory.CreateLogger(AuthenticationLog.Category);
        jwtBearer.Backchannel ??= AuthServerClient(jwtBearer, httpClients);
        var authServer = new AuthServerVerification(options);
        var events = jwtBearer.Events ??= new JwtBearerEvents();
        var callersMessageReceived = events.OnMessageReceived;
        events.OnMessageReceived = async context =>
        {
            await callersMessageReceived(context).ConfigureAwait(false);
            AuthServerVerification.RememberToken(context);
        };
        var callersAuthenticationFailed = events.OnAuthenticationFailed;
        events.OnAuthenticationFailed = async context =>
        {
            if (await authServer.TryVerifyAsync(context).ConfigureAwait(false))
                return;
            logger.TokenRejected(context.Exception);
            await callersAuthenticationFailed(context).ConfigureAwait(false);
        };
    }

    private static HttpClient AuthServerClient(JwtBearerOptions jwtBearer, IHttpClientFactory httpClients)
    {
        var client = httpClients.CreateClient(AuthServerClientName);
        client.Timeout = jwtBearer.BackchannelTimeout;
        return client;
    }
}
