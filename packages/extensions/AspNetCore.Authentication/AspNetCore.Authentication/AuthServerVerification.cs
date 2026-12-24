using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Supabase.AspNetCore.Authentication;

internal sealed class AuthServerVerification
{
    private const string BearerPrefix = "Bearer ";
    private const string SymmetricAlgorithmPrefix = "HS";
    private const string AccessTokenName = "access_token";
    private const string TokenLostToRedirect = "The Auth server redirected the request, which drops the access token.";
    private static readonly object TokenItem = new();

    private readonly string userUrl;
    private readonly string publishableKey;

    internal AuthServerVerification(SupabaseJwtBearerOptions options)
    {
        this.userUrl = SupabaseJwtBearerDefaults.AuthServerUrl(options.Url) + "/user";
        this.publishableKey = options.PublishableKey;
    }

    internal static void RememberToken(MessageReceivedContext context)
    {
        if (context.Token is { } token)
            context.HttpContext.Items[TokenItem] = token;
    }

    internal async Task<bool> TryVerifyAsync(AuthenticationFailedContext context)
    {
        if (context.Exception is not SecurityTokenInvalidSignatureException)
            return false;
        var token = TokenOf(context.HttpContext);
        var cancellation = context.HttpContext.RequestAborted;
        var configuration = await context.Options.ConfigurationManager!.GetConfigurationAsync(cancellation).ConfigureAwait(false);
        if (!NeedsAuthServer(new JsonWebToken(token), configuration))
            return false;
        var claims = await ValidateClaimsAsync(token, context.Options, configuration).ConfigureAwait(false);
        if (!claims.IsValid)
        {
            context.Exception = claims.Exception;
            return false;
        }

        if (await this.AskAuthServerAsync(context.Options.Backchannel, token, cancellation).ConfigureAwait(false) is { } rejection)
        {
            context.Exception = rejection;
            return false;
        }

        Adopt(context, await RaiseTokenValidatedAsync(context, claims, token).ConfigureAwait(false));
        return true;
    }

    private static async Task<TokenValidatedContext> RaiseTokenValidatedAsync(AuthenticationFailedContext context, TokenValidationResult claims, string token)
    {
        var validated = new TokenValidatedContext(context.HttpContext, context.Scheme, context.Options)
        {
            Principal = new ClaimsPrincipal(claims.ClaimsIdentity),
            SecurityToken = claims.SecurityToken,
            Properties = context.Properties,
        };
        validated.Properties.ExpiresUtc = SafeDateTime(claims.SecurityToken.ValidTo);
        validated.Properties.IssuedUtc = SafeDateTime(claims.SecurityToken.ValidFrom);
        if (context.Options.SaveToken)
            validated.Properties.StoreTokens(new[] { new AuthenticationToken { Name = AccessTokenName, Value = token } });
        await context.Options.Events.TokenValidated(validated).ConfigureAwait(false);
        return validated;
    }

    private static DateTime? SafeDateTime(DateTime dateTime) => dateTime == DateTime.MinValue ? null : dateTime;

    private static void Adopt(AuthenticationFailedContext context, TokenValidatedContext validated)
    {
        context.Principal = validated.Principal;
        context.Properties = validated.Properties;
        if (validated.Result?.Failure is { } failure)
            context.Fail(failure);
        else if (validated.Result?.None == true)
            context.NoResult();
        else
            context.Success();
    }

    private static string TokenOf(HttpContext httpContext) =>
        httpContext.Items[TokenItem] as string ?? httpContext.Request.Headers.Authorization.ToString()[BearerPrefix.Length..].Trim();

    private static bool NeedsAuthServer(JsonWebToken token, OpenIdConnectConfiguration configuration) =>
        token.Alg.StartsWith(SymmetricAlgorithmPrefix, StringComparison.Ordinal)
        || configuration.SigningKeys.All(key => key.KeyId != token.Kid);

    private static Task<TokenValidationResult> ValidateClaimsAsync(string token, JwtBearerOptions options, OpenIdConnectConfiguration configuration)
    {
        var validation = options.TokenValidationParameters.Clone();
        var issuers = new[] { configuration.Issuer };
        validation.ValidIssuers = validation.ValidIssuers?.Concat(issuers) ?? issuers;
        validation.SignatureValidator = (verifiedByAuthServer, _) => new JsonWebToken(verifiedByAuthServer);
        return new JsonWebTokenHandler { MapInboundClaims = options.MapInboundClaims }.ValidateTokenAsync(token, validation);
    }

    private async Task<AuthServerRejectedTokenException?> AskAuthServerAsync(HttpClient backchannel, string token, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, this.userUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("apikey", this.publishableKey);
        try
        {
            using var response = await backchannel.SendAsync(request, cancellation).ConfigureAwait(false);
            if (response.RequestMessage is { Headers.Authorization: null })
                return new AuthServerRejectedTokenException(new HttpRequestException(TokenLostToRedirect));
            return response.IsSuccessStatusCode ? null : new AuthServerRejectedTokenException(response.StatusCode);
        }
        catch (HttpRequestException unreachable)
        {
            return new AuthServerRejectedTokenException(unreachable);
        }
        catch (TaskCanceledException timeout) when (!cancellation.IsCancellationRequested)
        {
            return new AuthServerRejectedTokenException(timeout);
        }
    }
}
