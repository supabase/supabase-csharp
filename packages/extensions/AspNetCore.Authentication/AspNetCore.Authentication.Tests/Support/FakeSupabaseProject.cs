using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AspNetCore.Authentication.Tests.Support;

/// <summary>
/// A Supabase project's Auth server as a token validator sees it: an OIDC discovery document and a JWKS, served in
/// memory, plus the access tokens it issues. The API under test reaches it through <see cref="CreateHandler"/>.
/// </summary>
internal sealed class FakeSupabaseProject : IAsyncDisposable
{
    internal const string Url = "http://localhost";
    internal const string Issuer = Url + "/auth/v1";
    internal const string LegacyJwtSecret = "legacy-jwt-secret-with-at-least-32-characters";

    private readonly WebApplication server;
    private SigningKey[] publishedKeys;
    private int jwksFetches;

    private FakeSupabaseProject(WebApplication server)
    {
        this.server = server;
        this.publishedKeys = new[] { this.CurrentKey };
    }

    internal SigningKey CurrentKey { get; } = SigningKey.Es256();

    internal int JwksFetches => Volatile.Read(ref this.jwksFetches);

    internal static async Task<FakeSupabaseProject> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        var project = new FakeSupabaseProject(builder.Build());
        project.server.MapGet("/auth/v1/.well-known/openid-configuration", () => new { issuer = Issuer, jwks_uri = $"{Issuer}/.well-known/jwks.json" });
        project.server.MapGet("/auth/v1/.well-known/jwks.json", project.Jwks);
        await project.server.StartAsync();
        return project;
    }

    internal HttpMessageHandler CreateHandler() => this.server.GetTestServer().CreateHandler();

    internal void Publish(params SigningKey[] keys) => Volatile.Write(ref this.publishedKeys, keys);

    internal string IssueToken(Action<SecurityTokenDescriptor>? change = null) => this.IssueToken(this.CurrentKey, change);

    internal string IssueToken(SigningKey key, Action<SecurityTokenDescriptor>? change = null)
    {
        var token = UserToken(key);
        change?.Invoke(token);
        return new JsonWebTokenHandler().CreateToken(token);
    }

    public ValueTask DisposeAsync() => this.server.DisposeAsync();

    private IResult Jwks()
    {
        Interlocked.Increment(ref this.jwksFetches);
        return Results.Ok(new { keys = Volatile.Read(ref this.publishedKeys).Select(key => key.PublicJwk).ToArray() });
    }

    private static SecurityTokenDescriptor UserToken(SigningKey key) =>
        new()
        {
            Issuer = Issuer,
            Audience = "authenticated",
            IssuedAt = DateTime.UtcNow,
            NotBefore = DateTime.UtcNow,
            Expires = DateTime.UtcNow.AddHours(1),
            SigningCredentials = key.Credentials,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = Guid.NewGuid().ToString(),
                ["role"] = "authenticated",
                ["aal"] = "aal1",
                ["is_anonymous"] = false,
                ["email"] = "user@example.com",
                ["app_metadata"] = new Dictionary<string, object> { ["provider"] = "email", ["plan"] = "pro" },
            },
        };
}
