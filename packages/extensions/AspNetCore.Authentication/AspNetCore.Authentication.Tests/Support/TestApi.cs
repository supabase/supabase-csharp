using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Supabase.AspNetCore.Authentication;

namespace AspNetCore.Authentication.Tests.Support;

/// <summary>
/// A customer's API, in memory, protected by the authentication its test registers, and reaching the fake project's
/// Auth server when one is given. <c>/user</c> needs any
/// signed-in user, <c>/non-anonymous</c> and <c>/mfa</c> need the Supabase policies, and <c>/claims</c> echoes what the
/// claim helpers read. <c>/as-user/{call}</c> lets anyone in and makes one call through <see cref="IUserSupabaseClient"/>.
/// </summary>
internal sealed class TestApi : IAsyncDisposable
{
    private readonly WebApplication app;
    private readonly HttpClient client;

    private TestApi(WebApplication app)
    {
        this.app = app;
        this.client = app.GetTestClient();
    }

    internal static async Task<TestApi> StartAsync(FakeSupabaseProject? project, Action<AuthenticationBuilder> addAuthentication, ILoggerProvider? logging = null,
        Action<IServiceCollection>? addServices = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        if (project is not null)
        {
            builder.Services.PostConfigureAll<JwtBearerOptions>(jwtBearer => jwtBearer.BackchannelHttpHandler = project.CreateHandler());
            builder.Services.PostConfigureAll<HttpClientFactoryOptions>(http => http.HttpMessageHandlerBuilderActions.Add(handler => handler.PrimaryHandler = project.CreateHandler()));
        }

        addServices?.Invoke(builder.Services);
        builder.Logging.ClearProviders();
        if (logging is not null)
            builder.Logging.AddProvider(logging);
        addAuthentication(builder.Services.AddAuthentication());
        builder.Services.AddAuthorization();
        var app = builder.Build();
        app.MapGet("/user", (ClaimsPrincipal user) => user.GetSupabaseUserId().ToString()).RequireAuthorization();
        app.MapGet("/non-anonymous", () => Results.Ok()).RequireAuthorization(SupabasePolicies.NonAnonymousUser);
        app.MapGet("/mfa", () => Results.Ok()).RequireAuthorization(SupabasePolicies.Mfa);
        app.MapGet("/claims", (ClaimsPrincipal user) => new ClaimsSeen(user.Identity!.Name, user.FindFirst("email")?.Value, user.IsInRole("authenticated"),
            user.IsAnonymousSupabaseUser(), user.GetAppMetadata().GetProperty("plan").GetString())).RequireAuthorization();
        app.MapGet("/as-user/{call}", (string call, HttpContext context) => UserClientCalls.RunAsync(call, context.RequestServices.GetRequiredService<IUserSupabaseClient>()));
        await app.StartAsync();
        return new TestApi(app);
    }

    internal Task<HttpResponseMessage> GetAsync(string path, string? accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (accessToken is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return this.client.SendAsync(request);
    }

    internal Task<HttpResponseMessage> GetWithAuthorizationAsync(string path, string authorization)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("Authorization", authorization);
        return this.client.SendAsync(request);
    }

    public async ValueTask DisposeAsync()
    {
        this.client.Dispose();
        await this.app.DisposeAsync();
    }

    internal sealed record ClaimsSeen(string? Name, string? Email, bool InAuthenticatedRole, bool IsAnonymous, string? Plan);
}
