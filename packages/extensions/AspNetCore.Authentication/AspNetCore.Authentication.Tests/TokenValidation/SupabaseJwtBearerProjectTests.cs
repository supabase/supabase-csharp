using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using AspNetCore.Authentication.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.AspNetCore.Authentication;

namespace AspNetCore.Authentication.Tests.TokenValidation;

/// <summary>
/// <c>AddSupabaseJwtBearer</c> with only the project's URL and key, against the tokens a real Supabase project issues:
/// the local stack, which signs with an ES256 signing key, and its Auth server's <c>/user</c> endpoint. With
/// <c>AddSupabaseUserClient</c>, the API reads and writes the project's tables as the request's user.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class SupabaseJwtBearerProjectTests
{
    private static readonly string ProjectUrl = Environment.GetEnvironmentVariable("SUPABASE_CLI_URL") ?? "http://127.0.0.1:54321";

    private static readonly string AnonKey = Environment.GetEnvironmentVariable("SUPABASE_CLI_ANON_KEY") ??
        "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZS1kZW1vIiwicm9sZSI6ImFub24iLCJleHAiOjE5ODM4MTI5OTZ9.CRXP1A7WOeoJeXxjNni43kdQwgnWNReilDMblYTn_I0";

    private static readonly string SecretKey = Environment.GetEnvironmentVariable("SUPABASE_CLI_SECRET_KEY") ?? "sb_secret_N7UND0UgjKTVK-Uodkm0Hg_xSvEMPvz";

    private readonly HttpClient auth = new() { BaseAddress = new Uri($"{ProjectUrl}/auth/v1/") };
    private AnonymousSession? session;

    [TestInitialize]
    public async Task SignInAnonymously()
    {
        this.auth.DefaultRequestHeaders.Add("apikey", AnonKey);
        var response = await this.auth.PostAsJsonAsync("signup", new { });
        response.EnsureSuccessStatusCode();
        this.session = await response.Content.ReadFromJsonAsync<AnonymousSession>();
    }

    [TestCleanup]
    public async Task DeleteTheUser()
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"admin/users/{this.session!.User.Id}");
        request.Headers.Add("apikey", SecretKey);
        (await this.auth.SendAsync(request)).EnsureSuccessStatusCode();
        this.auth.Dispose();
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldAuthenticateTheUser_GivenTheProjectsAccessToken()
    {
        await using var api = await StartApiAsync();
        var response = await api.GetAsync("/user", this.session!.AccessToken);
        (await response.Content.ReadAsStringAsync()).Should().Be(this.session.User.Id, "the project's discovery document and JWKS are all the configuration needed");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRefuseTheAnonymousUser_GivenTheNonAnonymousUserPolicy()
    {
        await using var api = await StartApiAsync();
        (await api.GetAsync("/non-anonymous", this.session!.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectTheAnonKey_GivenItAsTheBearerToken()
    {
        await using var api = await StartApiAsync();
        (await api.GetAsync("/user", AnonKey)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "an API key is not a user's access token");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldAskTheAuthServer_GivenNoFetchedKeyMatchesTheToken()
    {
        await using var api = await StartApiAsync(WithoutSigningKeys);
        var response = await api.GetAsync("/user", this.session!.AccessToken);
        (await response.Content.ReadAsStringAsync()).Should().Be(this.session.User.Id, "the Auth server verifies a token the API cannot");
    }

    [TestMethod]
    public async Task AddSupabaseUserClient_ShouldReadAndWriteAsTheUser_GivenTheProjectsAccessToken()
    {
        await using var api = await StartApiAsync(addServices: services => services.AddSupabaseUserClient());
        var response = await api.GetAsync("/as-user/private-notes", this.session!.AccessToken);
        (await response.Content.ReadAsStringAsync()).Should().Be("1", "Row Level Security lets the user insert and read back their own note");
    }

    [TestMethod]
    public async Task AddSupabaseUserClient_ShouldReadAsTheAnonRole_GivenNoToken()
    {
        await using var api = await StartApiAsync(addServices: services => services.AddSupabaseUserClient());
        var response = await api.GetAsync("/as-user/table", null);
        (await response.Content.ReadAsStringAsync()).Should().Be("0", "Row Level Security shows no note to the anon role");
    }

    private static void WithoutSigningKeys(JwtBearerOptions jwtBearer) =>
        jwtBearer.Configuration = new OpenIdConnectConfiguration { Issuer = $"{ProjectUrl}/auth/v1" };

    private static Task<TestApi> StartApiAsync(Action<JwtBearerOptions>? configureJwtBearer = null, Action<IServiceCollection>? addServices = null) =>
        TestApi.StartAsync(null, authentication => authentication.AddSupabaseJwtBearer(options =>
        {
            options.Url = ProjectUrl;
            options.PublishableKey = AnonKey;
        }, configureJwtBearer ?? (_ => { })), addServices: addServices);

    private sealed record AnonymousSession(
        [property: JsonPropertyName("access_token")] string AccessToken,
        AnonymousUser User);

    private sealed record AnonymousUser(string Id);
}
