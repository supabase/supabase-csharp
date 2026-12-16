using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using AspNetCore.Authentication.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.AspNetCore.Authentication;

namespace AspNetCore.Authentication.Tests.TokenValidation;

/// <summary>
/// <c>AddSupabaseJwtBearer</c> against a fake project serving its discovery document and JWKS: which access tokens an
/// API accepts, and what the request's user looks like when it does.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class SupabaseJwtBearerTests
{
    private FakeSupabaseProject project = null!;

    [TestInitialize]
    public async Task StartProject() => this.project = await FakeSupabaseProject.StartAsync();

    [TestCleanup]
    public async Task StopProject() => await this.project.DisposeAsync();

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldAuthenticateTheUser_GivenATokenSignedWithTheProjectsKey()
    {
        var userId = Guid.NewGuid().ToString();
        await using var api = await this.StartApiAsync();
        var response = await api.GetAsync("/user", this.project.IssueToken(token => token.Claims["sub"] = userId));
        (await response.Content.ReadAsStringAsync()).Should().Be(userId, "the token's sub is the Supabase user id");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldAuthenticateTheUser_GivenAnRs256Key()
    {
        var rsaKey = SigningKey.Rs256();
        this.project.Publish(rsaKey);
        await using var api = await this.StartApiAsync();
        (await api.GetAsync("/user", this.project.IssueToken(rsaKey))).StatusCode.Should().Be(HttpStatusCode.OK, "projects can sign with RS256 keys");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldAuthenticateTheUser_GivenTheUrlEndsWithASlash()
    {
        await using var api = await this.StartApiAsync(options => options.Url = FakeSupabaseProject.Url + "/");
        (await api.GetAsync("/user", this.project.IssueToken())).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectTheRequest_GivenNoToken()
    {
        await using var api = await this.StartApiAsync();
        (await api.GetAsync("/user", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectTheToken_GivenItHasExpired()
    {
        await using var api = await this.StartApiAsync();
        var token = this.project.IssueToken(Expired);
        (await api.GetAsync("/user", token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectTheToken_GivenAnotherIssuer()
    {
        await using var api = await this.StartApiAsync();
        var token = this.project.IssueToken(token => token.Issuer = "https://another-project.supabase.co/auth/v1");
        (await api.GetAsync("/user", token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectTheToken_GivenAnotherAudience()
    {
        await using var api = await this.StartApiAsync();
        var token = this.project.IssueToken(token => token.Audience = "another-audience");
        (await api.GetAsync("/user", token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldAcceptAConfiguredAudience()
    {
        await using var api = await this.StartApiAsync(options => options.Audiences.Add("partner"));
        var token = this.project.IssueToken(token => token.Audience = "partner");
        (await api.GetAsync("/user", token)).StatusCode.Should().Be(HttpStatusCode.OK, "X-JWT-AUD and the admin API can give a user another audience");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectTheDefaultAudience_GivenConfiguredAudiencesReplaceIt()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Supabase:Url"] = FakeSupabaseProject.Url,
            ["Supabase:Audiences:0"] = "partner",
        }).Build();
        await using var api = await TestApi.StartAsync(this.project, authentication => authentication.AddSupabaseJwtBearer(configuration.GetSection("Supabase")));
        (await api.GetAsync("/user", this.project.IssueToken())).StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "configured audiences replace the default instead of adding to it");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectTheToken_GivenAKeyTheProjectDoesNotPublish()
    {
        await using var api = await this.StartApiAsync();
        (await api.GetAsync("/user", this.project.IssueToken(SigningKey.Es256()))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldAcceptTheToken_GivenTheProjectRotatedToANewKey()
    {
        await using var api = await this.StartApiAsync();
        await api.GetAsync("/user", this.project.IssueToken());
        var rotatedKey = SigningKey.Es256();
        this.project.Publish(this.project.CurrentKey, rotatedKey);
        (await StatusOnceKeysRefreshedAsync(api, this.project.IssueToken(rotatedKey))).Should().Be(HttpStatusCode.OK,
            "an unknown kid makes the validator fetch the JWKS again; IdentityModel 8 fetches it in the background");
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("legacy-key-id")]
    public async Task AddSupabaseJwtBearer_ShouldAcceptAnHs256Token_GivenTheLegacyJwtSecret(string? keyId)
    {
        await using var api = await this.StartApiAsync(options => options.LegacyJwtSecret = FakeSupabaseProject.LegacyJwtSecret);
        var token = this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret, keyId));
        (await api.GetAsync("/user", token)).StatusCode.Should().Be(HttpStatusCode.OK, "a legacy token carries a kid only when GOTRUE_JWT_KEY_ID is set");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldKeepAcceptingSigningKeys_GivenTheLegacyJwtSecret()
    {
        await using var api = await this.StartApiAsync(options => options.LegacyJwtSecret = FakeSupabaseProject.LegacyJwtSecret);
        (await api.GetAsync("/user", this.project.IssueToken())).StatusCode.Should().Be(HttpStatusCode.OK,
            "a project moving to signing keys holds tokens of both kinds");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectAnHs256Token_GivenNoLegacyJwtSecret()
    {
        await using var api = await this.StartApiAsync();
        var token = this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret));
        (await api.GetAsync("/user", token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectALegacyApiKey_GivenTheLegacyJwtSecret()
    {
        await using var api = await this.StartApiAsync(options => options.LegacyJwtSecret = FakeSupabaseProject.LegacyJwtSecret);
        var apiKey = this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret), LegacyApiKey);
        (await api.GetAsync("/user", apiKey)).StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "the anon and service_role keys are signed with the legacy secret but carry iss supabase and no aud");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldKeepSupabaseClaimNames()
    {
        var userId = Guid.NewGuid().ToString();
        await using var api = await this.StartApiAsync();
        var response = await api.GetAsync("/claims", this.project.IssueToken(token => token.Claims["sub"] = userId));
        (await response.Content.ReadFromJsonAsync<TestApi.ClaimsSeen>()).Should().Be(new TestApi.ClaimsSeen(userId, "user@example.com", true, false, "pro"),
            "claims keep their Supabase names, the name is sub, the role is role, and metadata stays JSON");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldReadIsAnonymous_GivenAnAnonymousUsersToken()
    {
        await using var api = await this.StartApiAsync();
        var response = await api.GetAsync("/claims", this.project.IssueToken(token => token.Claims["is_anonymous"] = true));
        (await response.Content.ReadFromJsonAsync<TestApi.ClaimsSeen>())!.IsAnonymous.Should().BeTrue();
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRefuseAnAnonymousUser_GivenTheNonAnonymousUserPolicy()
    {
        await using var api = await this.StartApiAsync();
        var token = this.project.IssueToken(token => token.Claims["is_anonymous"] = true);
        (await api.GetAsync("/non-anonymous", token)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldLetASignedInUserThrough_GivenTheNonAnonymousUserPolicy()
    {
        await using var api = await this.StartApiAsync();
        (await api.GetAsync("/non-anonymous", this.project.IssueToken())).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [TestMethod]
    [DataRow("aal1", HttpStatusCode.Forbidden)]
    [DataRow("aal2", HttpStatusCode.OK)]
    public async Task AddSupabaseJwtBearer_ShouldRequireMultiFactorAuthentication_GivenTheMfaPolicy(string aal, HttpStatusCode expected)
    {
        await using var api = await this.StartApiAsync();
        (await api.GetAsync("/mfa", this.project.IssueToken(token => token.Claims["aal"] = aal))).StatusCode.Should().Be(expected);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldAuthenticateTheUser_GivenItsOwnSchemeNextToAnotherBearerScheme()
    {
        await using var api = await TestApi.StartAsync(this.project, authentication =>
        {
            authentication.Services.Configure<AuthenticationOptions>(options => options.DefaultScheme = "Supabase");
            authentication.AddJwtBearer().AddSupabaseJwtBearer("Supabase", options => options.Url = FakeSupabaseProject.Url);
        });
        (await api.GetAsync("/user", this.project.IssueToken())).StatusCode.Should().Be(HttpStatusCode.OK,
            "an API that already validates other issuers' tokens under Bearer adds Supabase under its own name");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldBindTheSchemesOwnOptions_GivenASchemeNameAndAConfigurationSection()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Supabase:Url"] = FakeSupabaseProject.Url }).Build();
        await using var api = await TestApi.StartAsync(this.project, authentication =>
        {
            authentication.Services.Configure<AuthenticationOptions>(options => options.DefaultScheme = "Supabase");
            authentication.AddSupabaseJwtBearer("Supabase", configuration.GetSection("Supabase"));
        });
        (await api.GetAsync("/user", this.project.IssueToken())).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldApplyTheCallersJwtBearerOptionsLast()
    {
        await using var api = await TestApi.StartAsync(this.project, authentication => authentication.AddSupabaseJwtBearer(options => options.Url = FakeSupabaseProject.Url,
            jwtBearer => jwtBearer.TokenValidationParameters.ValidAudiences = new[] { "partner" }));
        (await api.GetAsync("/user", this.project.IssueToken())).StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "what the caller sets on JwtBearerOptions wins over the Supabase defaults");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldBindTheOptions_GivenAConfigurationSectionAndJwtBearerOptions()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Supabase:Url"] = FakeSupabaseProject.Url }).Build();
        await using var api = await TestApi.StartAsync(this.project, authentication => authentication.AddSupabaseJwtBearer(configuration.GetSection("Supabase"),
            jwtBearer => jwtBearer.TokenValidationParameters.ValidAudiences = new[] { "partner" }));
        (await api.GetAsync("/user", this.project.IssueToken(token => token.Audience = "partner"))).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task<HttpStatusCode> StatusOnceKeysRefreshedAsync(TestApi api, string token)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var status = (await api.GetAsync("/user", token)).StatusCode;
        while (status != HttpStatusCode.OK && !timeout.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50));
            status = (await api.GetAsync("/user", token)).StatusCode;
        }
        return status;
    }

    internal static void Expired(SecurityTokenDescriptor token)
    {
        token.IssuedAt = DateTime.UtcNow.AddHours(-2);
        token.NotBefore = DateTime.UtcNow.AddHours(-2);
        token.Expires = DateTime.UtcNow.AddHours(-1);
    }

    private static void LegacyApiKey(SecurityTokenDescriptor token)
    {
        token.Issuer = "supabase";
        token.Audience = null;
        token.Claims = new Dictionary<string, object> { ["role"] = "service_role", ["ref"] = "xyz" };
    }

    private Task<TestApi> StartApiAsync(Action<SupabaseJwtBearerOptions>? configure = null) =>
        TestApi.StartAsync(this.project, authentication => authentication.AddSupabaseJwtBearer(options =>
        {
            options.Url = FakeSupabaseProject.Url;
            configure?.Invoke(options);
        }));
}
