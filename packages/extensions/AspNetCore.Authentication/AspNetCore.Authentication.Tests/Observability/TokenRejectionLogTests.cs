using System;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using AspNetCore.Authentication.Tests.Support;
using AspNetCore.Authentication.Tests.TokenValidation;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.AspNetCore.Authentication;
using Supabase.TestSupport;

namespace AspNetCore.Authentication.Tests.Observability;

/// <summary>
/// Why a token was rejected, as the package logs it: one event per reason, and never the token or its claims.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class TokenRejectionLogTests
{
    private FakeSupabaseProject project = null!;

    [TestInitialize]
    public async Task StartProject() => this.project = await FakeSupabaseProject.StartAsync();

    [TestCleanup]
    public async Task StopProject() => await this.project.DisposeAsync();

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldLogTheReason_GivenAnExpiredToken() =>
        (await this.RejectionLoggedFor(this.project.IssueToken(SupabaseJwtBearerTests.Expired))).Should().Be(Rejection("TokenExpired",
            "Supabase access token rejected: it has expired. The client should refresh its session and retry."));

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldLogTheReason_GivenAnotherIssuer() =>
        (await this.RejectionLoggedFor(this.project.IssueToken(token => token.Issuer = "https://another-project.supabase.co/auth/v1"))).Should().Be(Rejection("TokenIssuerRejected",
            "Supabase access token rejected: it was not issued by the Auth server of the configured project."));

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldLogTheReason_GivenAnotherAudience() =>
        (await this.RejectionLoggedFor(this.project.IssueToken(token => token.Audience = "another-audience"))).Should().Be(Rejection("TokenAudienceRejected",
            "Supabase access token rejected: its audience is not one of SupabaseJwtBearerOptions.Audiences. API keys carry no audience and are never accepted as user tokens."));

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldLogTheAuthServersAnswer_GivenItRejectsTheToken() =>
        (await this.RejectionLoggedFor(this.project.ForgeToken(SigningKey.Es256()))).Should().Be(Rejection("TokenRejectedByAuthServer",
            "Supabase access token rejected: the project's Auth server answered 401 when asked to verify it. If it rejects every such token, check SupabaseJwtBearerOptions.PublishableKey."));

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldLogTheReason_GivenATokenTheAuthServerWouldVerifyHasExpired() =>
        (await this.RejectionLoggedFor(this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret), SupabaseJwtBearerTests.Expired)))
        .Should().Be(Rejection("TokenExpired", "Supabase access token rejected: it has expired. The client should refresh its session and retry."));

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldWarn_GivenTheAuthServerIsUnreachable()
    {
        var capture = new LogCapture(LogLevel.Warning);
        await using var api = await this.StartApiAsync(capture.Logger);
        this.project.Unreachable = true;
        await api.GetAsync("/user", this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret)));
        capture.Records.Should().ContainSingle().Which.Should().Be(new LogCapture.Record(LogLevel.Warning, "AuthServerUnreachable",
            "Supabase access token rejected: the project's Auth server could not be reached to verify it."));
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldLogTheReason_GivenAForgedSignature() =>
        (await this.RejectionLoggedFor(this.project.IssueToken(SigningKey.Es256(this.project.CurrentKey.KeyId)))).Should().Be(Rejection("TokenSignatureInvalid",
            "Supabase access token rejected: its signature is invalid."));

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldLogTheReason_GivenAValueThatIsNotAJwt() =>
        (await this.RejectionLoggedFor("not-a-jwt")).Should().Be(Rejection("TokenMalformed", "Supabase access token rejected: the bearer value is not a JWT."));

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldLogTheErrorType_GivenAnyOtherRejection()
    {
        var capture = new LogCapture();
        await using var api = await this.StartApiAsync(capture.Logger);
        await api.GetAsync("/user", this.project.IssueToken(NotYetValid));
        capture.Records.Should().ContainSingle().Which.Should().Be(Rejection("TokenRejected",
            $"Supabase access token rejected: {nameof(SecurityTokenNotYetValidException)}."));
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldNotLogTheTokenOrItsClaims()
    {
        var capture = new LogCapture();
        var userId = Guid.NewGuid().ToString();
        var token = this.project.IssueToken(token =>
        {
            SupabaseJwtBearerTests.Expired(token);
            token.Claims["sub"] = userId;
        });
        await using var api = await this.StartApiAsync(capture.Logger);
        await api.GetAsync("/user", token);
        capture.Records.Select(record => record.Message).Should().NotContain(message => message.Contains(token) || message.Contains(userId) || message.Contains("user@example.com"));
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldStillRunTheCallersHandler_GivenTheCallerHandlesFailures()
    {
        var capture = new LogCapture();
        var callersHandlerRan = false;
        await using var api = await TestApi.StartAsync(this.project, authentication => authentication.AddSupabaseJwtBearer(SupabaseJwtBearerTests.UseTheProject,
            jwtBearer => jwtBearer.Events = new JwtBearerEvents { OnAuthenticationFailed = _ => Task.FromResult(callersHandlerRan = true) }), LogCaptureProvider.For(capture.Logger));
        await api.GetAsync("/user", "not-a-jwt");
        new { callersHandlerRan, logged = capture.Records.Any(record => record.EventName == "TokenMalformed") }.Should().Be(new { callersHandlerRan = true, logged = true });
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldStillRejectTheToken_GivenABrokenLogger()
    {
        await using var api = await this.StartApiAsync(LogCapture.Throwing());
        (await api.GetAsync("/user", "not-a-jwt")).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "a failing logger must not turn a 401 into a 500");
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldNotLog_GivenTheCategoryIsDisabled()
    {
        var capture = new LogCapture(LogLevel.Critical);
        await using var api = await this.StartApiAsync(capture.Logger);
        await api.GetAsync("/user", "not-a-jwt");
        await api.GetAsync("/user", this.project.ForgeToken(SigningKey.Es256()));
        this.project.Unreachable = true;
        await api.GetAsync("/user", this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret)));
        capture.Records.Should().BeEmpty();
    }

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldNotLogARejection_GivenTheAuthServerVerifiesTheToken()
    {
        var capture = new LogCapture();
        var callersHandlerRan = false;
        await using var api = await TestApi.StartAsync(this.project, authentication => authentication.AddSupabaseJwtBearer(SupabaseJwtBearerTests.UseTheProject,
            jwtBearer => jwtBearer.Events = new JwtBearerEvents { OnAuthenticationFailed = _ => Task.FromResult(callersHandlerRan = true) }), LogCaptureProvider.For(capture.Logger));
        await api.GetAsync("/user", this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret)));
        new { callersHandlerRan, capture.Records.Count }.Should().Be(new { callersHandlerRan = false, Count = 0 }, "a token the Auth server verified is not a failure");
    }

    private async Task<LogCapture.Record> RejectionLoggedFor(string token)
    {
        var capture = new LogCapture();
        await using var api = await this.StartApiAsync(capture.Logger);
        await api.GetAsync("/user", token);
        return capture.Records.Single();
    }

    private static LogCapture.Record Rejection(string eventName, string message) => new(LogLevel.Information, eventName, message);

    private static void NotYetValid(SecurityTokenDescriptor token)
    {
        token.NotBefore = DateTime.UtcNow.AddHours(1);
        token.Expires = DateTime.UtcNow.AddHours(2);
    }

    private Task<TestApi> StartApiAsync(ILogger logger, Action<SupabaseJwtBearerOptions>? configure = null) =>
        TestApi.StartAsync(this.project, authentication => authentication.AddSupabaseJwtBearer(options =>
        {
            SupabaseJwtBearerTests.UseTheProject(options);
            configure?.Invoke(options);
        }), LogCaptureProvider.For(logger));
}
