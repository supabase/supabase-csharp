using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using AspNetCore.Authentication.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.AspNetCore.Authentication;

namespace AspNetCore.Authentication.Tests.TokenValidation;

/// <summary>
/// <c>AddSupabaseJwtBearer</c> against a fake project serving its discovery document, JWKS and <c>/user</c> endpoint:
/// which access tokens an API accepts, when it asks the Auth server, and what the request's user looks like.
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
            ["Supabase:PublishableKey"] = FakeSupabaseProject.PublishableKey,
            ["Supabase:Audiences:0"] = "partner",
        }).Build();
        await using var api = await TestApi.StartAsync(this.project, authentication => authentication.AddSupabaseJwtBearer(configuration.GetSection("Supabase")));
        (await api.GetAsync("/user", this.project.IssueToken())).StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "configured audiences replace the default instead of adding to it");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldVerifyTheTokenLocally_GivenItIsSignedWithAFetchedKey()
    {
        await using var api = await this.StartApiAsync();
        (await api.GetAsync("/user", this.project.IssueToken())).StatusCode.Should().Be(HttpStatusCode.OK);
        this.project.UserRequests.Should().Be(0, "a token signed with a published key needs no call to the Auth server");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectTheToken_GivenAKeyTheProjectDoesNotKnow()
    {
        await using var api = await this.StartApiAsync();
        (await api.GetAsync("/user", this.project.ForgeToken(SigningKey.Es256()))).StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "the Auth server does not recognise a token it did not issue");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldAskTheAuthServer_GivenAKeyTheApiHasNotFetchedYet()
    {
        await using var api = await this.StartApiAsync();
        var rotatedKey = SigningKey.Es256();
        this.project.Publish(this.project.CurrentKey, rotatedKey);
        (await api.GetAsync("/user", this.project.IssueToken(rotatedKey))).StatusCode.Should().Be(HttpStatusCode.OK,
            "like supabase-js getClaims, a token whose kid is not among the fetched keys is verified by the Auth server");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldVerifyARotatedKeyLocally_GivenTheKeysWereFetchedAgain()
    {
        await using var api = await this.StartApiAsync();
        var rotatedKey = SigningKey.Es256();
        this.project.Publish(this.project.CurrentKey, rotatedKey);
        (await this.VerifiedLocallyOnceKeysRefreshedAsync(api, this.project.IssueToken(rotatedKey))).Should().BeTrue(
            "an unknown kid makes the validator fetch the JWKS again; IdentityModel 8 fetches it in the background");
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("legacy-key-id")]
    public async Task AddSupabaseJwtBearer_ShouldAskTheAuthServer_GivenAnHs256Token(string? keyId)
    {
        await using var api = await this.StartApiAsync();
        var token = this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret, keyId));
        (await api.GetAsync("/user", token)).StatusCode.Should().Be(HttpStatusCode.OK, "a legacy token carries a kid only when GOTRUE_JWT_KEY_ID is set");
        this.project.UserRequests.Should().Be(1);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectAnHs256Token_GivenTheAuthServerRejectsIt()
    {
        await using var api = await this.StartApiAsync();
        var token = this.project.ForgeToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret));
        (await api.GetAsync("/user", token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldSendThePublishableKey_GivenItAsksTheAuthServer()
    {
        await using var api = await this.StartApiAsync(options => options.PublishableKey = "another-key");
        var token = this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret));
        (await api.GetAsync("/user", token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "the Auth server refuses requests without the project's key");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectTheToken_GivenTheAuthServerIsUnreachable()
    {
        await using var api = await this.StartApiAsync();
        this.project.Unreachable = true;
        var token = this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret));
        (await api.GetAsync("/user", token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "a token nobody could verify is not trusted");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectTheToken_GivenTheAuthServerTimesOut()
    {
        this.project.UserDelay = TimeSpan.FromSeconds(30);
        await using var api = await this.StartApiAsync(configureJwtBearer: jwtBearer => jwtBearer.BackchannelTimeout = TimeSpan.FromMilliseconds(200));
        var token = this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret));
        (await api.GetAsync("/user", token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldAskTheAuthServer_GivenTheCallerReadsTheTokenFromTheQuery()
    {
        await using var api = await this.StartApiAsync(configureJwtBearer: jwtBearer => jwtBearer.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                context.Token = context.Request.Query["access_token"];
                return Task.CompletedTask;
            },
        });
        var token = this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret));
        (await api.GetAsync($"/user?access_token={token}", null)).StatusCode.Should().Be(HttpStatusCode.OK, "SignalR clients send the token in the query");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldAskTheAuthServer_GivenTheSchemeInLowercaseAndExtraSpaces()
    {
        await using var api = await this.StartApiAsync();
        var token = this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret));
        (await api.GetWithAuthorizationAsync("/user", $"bearer  {token} ")).StatusCode.Should().Be(HttpStatusCode.OK,
            "the token is read from the header as JwtBearer reads it");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldAskTheAuthServer_GivenTheCallerSetsTheConfiguration()
    {
        await using var api = await TestApi.StartAsync(this.project, authentication =>
        {
            authentication.Services.AddHttpClient("Supabase.AspNetCore.Authentication").ConfigurePrimaryHttpMessageHandler(this.project.CreateHandler);
            authentication.AddSupabaseJwtBearer(UseTheProject,
                jwtBearer => jwtBearer.Configuration = new OpenIdConnectConfiguration { Issuer = FakeSupabaseProject.Issuer });
        });
        (await api.GetAsync("/user", this.project.IssueToken())).StatusCode.Should().Be(HttpStatusCode.OK,
            "JwtBearer creates no backchannel for a fixed configuration, so the Auth server is reached with a client of its own");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldAskTheAuthServer_GivenAnHs256TokenWhoseKidMatchesAPublishedKey()
    {
        await using var api = await this.StartApiAsync();
        var token = this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret, this.project.CurrentKey.KeyId));
        (await api.GetAsync("/user", token)).StatusCode.Should().Be(HttpStatusCode.OK, "like supabase-js, a symmetric token always goes to the Auth server");
    }

    [TestMethod]
    [DataRow(false, "The project's Auth server answered 401 when asked to verify the token.")]
    [DataRow(true, "The project's Auth server could not be reached to verify the token.")]
    public async Task AddSupabaseJwtBearer_ShouldGiveTheCallersHandlerTheReason_GivenTheAuthServerDidNotVerifyTheToken(bool unreachable, string reason)
    {
        string? reasonSeen = null;
        await using var api = await this.StartApiAsync(configureJwtBearer: jwtBearer => jwtBearer.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                reasonSeen = context.Exception.Message;
                return Task.CompletedTask;
            },
        });
        this.project.Unreachable = unreachable;
        await api.GetAsync("/user", this.project.ForgeToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret)));
        reasonSeen.Should().Be(reason);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldKeepTheCallersIssuers_GivenTheAuthServerVerifiesTheToken()
    {
        const string otherIssuer = "https://auth.example.com";
        await using var api = await this.StartApiAsync(configureJwtBearer: jwtBearer => jwtBearer.TokenValidationParameters.ValidIssuers = new[] { otherIssuer });
        var legacy = SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret);
        new[]
        {
            (await api.GetAsync("/user", this.project.IssueToken(legacy))).StatusCode,
            (await api.GetAsync("/user", this.project.IssueToken(legacy, token => token.Issuer = otherIssuer))).StatusCode,
        }.Should().AllBeEquivalentTo(HttpStatusCode.OK, "the project's issuer is added to the caller's, as JwtBearer does");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldMapClaimsAsTheCallerChose_GivenTheAuthServerVerifiesTheToken()
    {
        await using var api = await this.StartApiAsync(configureJwtBearer: jwtBearer => jwtBearer.MapInboundClaims = true);
        var verifiedLocally = await (await api.GetAsync("/claims", this.project.IssueToken())).Content.ReadFromJsonAsync<TestApi.ClaimsSeen>();
        var verifiedByAuthServer = await (await api.GetAsync("/claims", this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret))))
            .Content.ReadFromJsonAsync<TestApi.ClaimsSeen>();
        verifiedByAuthServer.Should().Be(verifiedLocally, "a token's claims read the same whichever way it was verified");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRunTheCallersTokenValidatedHandler_GivenTheAuthServerVerifiesTheToken()
    {
        string? subjectSeen = null;
        await using var api = await this.StartApiAsync(configureJwtBearer: jwtBearer => jwtBearer.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                subjectSeen = ((JsonWebToken) context.SecurityToken).Subject;
                return Task.CompletedTask;
            },
        });
        var response = await api.GetAsync("/user", this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret)));
        subjectSeen.Should().Be(await response.Content.ReadAsStringAsync());
    }

    [TestMethod]
    [DataRow(true, "The user was revoked.")]
    [DataRow(false, null)]
    public async Task AddSupabaseJwtBearer_ShouldRejectTheToken_GivenTheCallersTokenValidatedHandlerRefusesATokenTheAuthServerVerified(bool fail, string? failure)
    {
        string? failureSeen = null;
        await using var api = await this.StartApiAsync(configureJwtBearer: jwtBearer => jwtBearer.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                if (fail)
                    context.Fail("The user was revoked.");
                else
                    context.NoResult();
                return Task.CompletedTask;
            },
            OnChallenge = context =>
            {
                failureSeen = context.AuthenticateFailure?.Message;
                return Task.CompletedTask;
            },
        });
        var token = this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret));
        (await api.GetAsync("/user", token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        failureSeen.Should().Be(failure);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AddSupabaseJwtBearer_ShouldGiveTheCallersTokenValidatedHandlerTheTokensLifetime_GivenTheAuthServerVerifiesTheToken(bool withNotBefore)
    {
        var lifetimes = new List<(DateTimeOffset? Expires, DateTimeOffset? Issued)>();
        await using var api = await this.StartApiAsync(configureJwtBearer: jwtBearer => jwtBearer.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                lifetimes.Add((context.Properties.ExpiresUtc, context.Properties.IssuedUtc));
                return Task.CompletedTask;
            },
        });
        var issuedAt = DateTime.UtcNow.AddMinutes(-1);
        void SameLifetime(SecurityTokenDescriptor token)
        {
            token.IssuedAt = issuedAt;
            token.NotBefore = withNotBefore ? issuedAt : null;
            token.Expires = issuedAt.AddHours(1);
        }

        await api.GetAsync("/user", this.project.IssueToken(SameLifetime));
        await api.GetAsync("/user", this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret), SameLifetime));
        lifetimes.Should().HaveCount(2);
        lifetimes[1].Should().Be(lifetimes[0], "the Auth server path reports the lifetime the local path does");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRunTheCallersHandler_GivenItIsSetOnTheDefaultEvents()
    {
        var validated = false;
        await using var api = await this.StartApiAsync(configureJwtBearer: jwtBearer => jwtBearer.Events.OnTokenValidated = _ =>
        {
            validated = true;
            return Task.CompletedTask;
        });
        (await api.GetAsync("/user", this.project.IssueToken())).StatusCode.Should().Be(HttpStatusCode.OK);
        validated.Should().BeTrue("the events exist before the caller's delegate runs, on .NET 8 too");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectWithoutAskingTheAuthServer_GivenAnExpiredHs256Token()
    {
        await using var api = await this.StartApiAsync();
        var token = this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret), Expired);
        (await api.GetAsync("/user", token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        this.project.UserRequests.Should().Be(0, "expiry is checked locally first, as supabase-js does");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectWithoutAskingTheAuthServer_GivenAnHs256TokenFromAnotherIssuer()
    {
        await using var api = await this.StartApiAsync();
        var token = this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret),
            token => token.Issuer = "https://another-project.supabase.co/auth/v1");
        (await api.GetAsync("/user", token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        this.project.UserRequests.Should().Be(0);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectWithoutAskingTheAuthServer_GivenALegacyApiKey()
    {
        await using var api = await this.StartApiAsync();
        var apiKey = this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret), LegacyApiKey);
        (await api.GetAsync("/user", apiKey)).StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "the anon and service_role keys are signed with the legacy secret but carry iss supabase and no aud");
        this.project.UserRequests.Should().Be(0);
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldNotAskTheAuthServer_GivenAForgedSignatureOnAFetchedKey()
    {
        await using var api = await this.StartApiAsync();
        var forged = this.project.ForgeToken(SigningKey.Es256(this.project.CurrentKey.KeyId));
        (await api.GetAsync("/user", forged)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        this.project.UserRequests.Should().Be(0, "a known kid with a bad signature is rejected locally, as supabase-js does");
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
            authentication.AddJwtBearer().AddSupabaseJwtBearer("Supabase", UseTheProject);
        });
        (await api.GetAsync("/user", this.project.IssueToken())).StatusCode.Should().Be(HttpStatusCode.OK,
            "an API that already validates other issuers' tokens under Bearer adds Supabase under its own name");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldBindTheSchemesOwnOptions_GivenASchemeNameAndAConfigurationSection()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(ProjectSettings()).Build();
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
        await using var api = await TestApi.StartAsync(this.project, authentication => authentication.AddSupabaseJwtBearer(UseTheProject,
            jwtBearer => jwtBearer.TokenValidationParameters.ValidAudiences = new[] { "partner" }));
        (await api.GetAsync("/user", this.project.IssueToken())).StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "what the caller sets on JwtBearerOptions wins over the Supabase defaults");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldBindTheOptions_GivenAConfigurationSectionAndJwtBearerOptions()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(ProjectSettings()).Build();
        await using var api = await TestApi.StartAsync(this.project, authentication => authentication.AddSupabaseJwtBearer(configuration.GetSection("Supabase"),
            jwtBearer => jwtBearer.TokenValidationParameters.ValidAudiences = new[] { "partner" }));
        (await api.GetAsync("/user", this.project.IssueToken(token => token.Audience = "partner"))).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<bool> VerifiedLocallyOnceKeysRefreshedAsync(TestApi api, string token)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!timeout.IsCancellationRequested)
        {
            var userRequests = this.project.UserRequests;
            var status = (await api.GetAsync("/user", token)).StatusCode;
            if (status == HttpStatusCode.OK && this.project.UserRequests == userRequests)
                return true;
            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }
        return false;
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

    private static Dictionary<string, string?> ProjectSettings() =>
        new() { ["Supabase:Url"] = FakeSupabaseProject.Url, ["Supabase:PublishableKey"] = FakeSupabaseProject.PublishableKey };

    internal static void UseTheProject(SupabaseJwtBearerOptions options)
    {
        options.Url = FakeSupabaseProject.Url;
        options.PublishableKey = FakeSupabaseProject.PublishableKey;
    }

    private Task<TestApi> StartApiAsync(Action<SupabaseJwtBearerOptions>? configure = null, Action<JwtBearerOptions>? configureJwtBearer = null) =>
        TestApi.StartAsync(this.project, authentication => authentication.AddSupabaseJwtBearer(options =>
        {
            UseTheProject(options);
            configure?.Invoke(options);
        }, configureJwtBearer ?? (_ => { })));
}
