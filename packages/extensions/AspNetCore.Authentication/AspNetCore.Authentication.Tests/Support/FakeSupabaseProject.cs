using System;
using System.Collections.Concurrent;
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
/// A Supabase project's Auth server as a token validator sees it: an OIDC discovery document, a JWKS, and the
/// <c>/user</c> endpoint that verifies any token it issued, served in memory, plus the access tokens it issues. Its
/// Database, Storage and Edge Functions endpoints answer <c>[]</c> and record who called them. The API under test reaches
/// it through <see cref="CreateHandler"/>.
/// </summary>
internal sealed class FakeSupabaseProject : IAsyncDisposable
{
    internal const string Url = "http://localhost";
    internal const string Issuer = Url + "/auth/v1";
    internal const string LegacyJwtSecret = "legacy-jwt-secret-with-at-least-32-characters";
    internal const string PublishableKey = "sb_publishable_test";

    private readonly WebApplication server;
    private readonly ConcurrentDictionary<string, bool> issuedTokens = new();
    private readonly ConcurrentQueue<DataRequest> dataRequests = new();
    private SigningKey[] publishedKeys;
    private int jwksFetches;
    private int userRequests;

    private FakeSupabaseProject(WebApplication server)
    {
        this.server = server;
        this.publishedKeys = new[] { this.CurrentKey };
    }

    internal SigningKey CurrentKey { get; } = SigningKey.Es256();

    internal int JwksFetches => Volatile.Read(ref this.jwksFetches);

    internal int UserRequests => Volatile.Read(ref this.userRequests);

    internal IReadOnlyCollection<DataRequest> DataRequests => this.dataRequests;

    internal bool Unreachable { get; set; }

    internal TimeSpan UserDelay { get; set; }

    internal static async Task<FakeSupabaseProject> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        var project = new FakeSupabaseProject(builder.Build());
        project.server.MapGet("/auth/v1/.well-known/openid-configuration", () => new { issuer = Issuer, jwks_uri = $"{Issuer}/.well-known/jwks.json" });
        project.server.MapGet("/auth/v1/.well-known/jwks.json", project.Jwks);
        project.server.MapGet("/auth/v1/user", project.User);
        project.server.Map("/rest/v1/{**path}", project.Data);
        project.server.Map("/storage/v1/{**path}", project.Data);
        project.server.Map("/functions/v1/{**path}", project.Data);
        await project.server.StartAsync();
        return project;
    }

    internal HttpMessageHandler CreateHandler() => new UnreachableWhenAsked(this, this.server.GetTestServer().CreateHandler());

    internal void Publish(params SigningKey[] keys) => Volatile.Write(ref this.publishedKeys, keys);

    internal string IssueToken(Action<SecurityTokenDescriptor>? change = null) => this.IssueToken(this.CurrentKey, change);

    internal string IssueToken(SigningKey key, Action<SecurityTokenDescriptor>? change = null)
    {
        var token = this.ForgeToken(key, change);
        this.issuedTokens[token] = true;
        return token;
    }

    internal string ForgeToken(SigningKey key, Action<SecurityTokenDescriptor>? change = null)
    {
        var token = UserToken(key);
        change?.Invoke(token);
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(token);
    }

    public ValueTask DisposeAsync() => this.server.DisposeAsync();

    private IResult Jwks()
    {
        Interlocked.Increment(ref this.jwksFetches);
        return Results.Ok(new { keys = Volatile.Read(ref this.publishedKeys).Select(key => key.PublicJwk).ToArray() });
    }

    private async Task<IResult> User(HttpRequest request)
    {
        Interlocked.Increment(ref this.userRequests);
        await Task.Delay(this.UserDelay, request.HttpContext.RequestAborted);
        var token = request.Headers.Authorization.ToString().Replace("Bearer ", string.Empty, StringComparison.Ordinal);
        return request.Headers["apikey"] == PublishableKey && this.issuedTokens.ContainsKey(token) ? Results.Ok(new { id = "user" }) : Results.Unauthorized();
    }

    private IResult Data(HttpRequest request)
    {
        this.dataRequests.Enqueue(new DataRequest(request.Path, request.Headers.Authorization.ToString(), request.Headers["apikey"].ToString(),
            request.Headers["X-Test"].ToString()));
        return Results.Content("[]", "application/json");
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

    internal sealed record DataRequest(string Path, string Authorization, string ApiKey, string TestHeader);

    private sealed class UnreachableWhenAsked(FakeSupabaseProject project, HttpMessageHandler server) : DelegatingHandler(server)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            project.Unreachable && request.RequestUri!.AbsolutePath == "/auth/v1/user" ? throw new HttpRequestException("connection refused") : base.SendAsync(request, cancellationToken);
    }
}
