#region

using System.Net.Http;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue.Mfa;
using WireMock.RequestBuilders;
using static Supabase.Gotrue.StatelessClient;
using StatelessClient = Supabase.Gotrue.StatelessClient;

#endregion

namespace Gotrue.Tests.Stateless;

/// <summary>
///     The stateless client's multi-factor operations send the request their endpoint expects with the caller's access
///     token and return what the server answered.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class StatelessMfaContractTests
{
    private const string AccessToken = "user-access-token";

    private const string UserWithFactors =
        """
        { "id": "user-1", "factors": [
          { "id": "factor-totp", "factor_type": "totp", "status": "verified" },
          { "id": "factor-pending", "factor_type": "totp", "status": "unverified" } ] }
        """;

    private const string UserWithWebAuthnFactors =
        """
        { "id": "user-1", "factors": [
          { "id": "factor-totp", "factor_type": "totp", "status": "verified" },
          { "id": "factor-webauthn-pending", "factor_type": "webauthn", "status": "unverified" },
          { "id": "factor-webauthn", "factor_type": "webauthn", "status": "verified" } ] }
        """;

    private MockGotrueServer server = null!;
    private StatelessClientOptions options = null!;
    private StatelessClient client = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        this.server = new MockGotrueServer();
        this.options = new StatelessClientOptions { Url = this.server.Url };
        this.client = new StatelessClient();
    }

    [TestCleanup]
    public void TestCleanup() => this.server.Dispose();

    [TestMethod]
    public async Task Enroll_ShouldPostTheFactorToFactors_GivenAnAccessToken()
    {
        this.server.StubJson(Request.Create().WithPath("/factors").UsingPost(), """{ "id": "factor-1", "type": "totp" }""");
        var enrollment = await this.client.Enroll(AccessToken, new MfaEnrollParams { FactorType = "totp", Issuer = "Supabase", FriendlyName = "phone" }, this.options);
        using var scope = new AssertionScope();
        enrollment!.Id.Should().Be("factor-1");
        this.server.VerifySingleReceivedRequest().WithPath("/factors").WithExactJsonBody("factor_type", "totp").WithHeader("Authorization", $"Bearer {AccessToken}");
    }

    [TestMethod]
    public async Task Challenge_ShouldPostToTheFactorChallenge_GivenAnAccessToken()
    {
        this.server.StubJson(Request.Create().WithPath("/factors/factor-1/challenge").UsingPost(), """{ "id": "challenge-1", "expires_at": 1700000000 }""");
        var challenge = await this.client.Challenge(AccessToken, new MfaChallengeParams { FactorId = "factor-1" }, this.options);
        using var scope = new AssertionScope();
        challenge!.Id.Should().Be("challenge-1");
        this.server.VerifySingleReceivedRequest().WithPath("/factors/factor-1/challenge").WithHeader("Authorization", $"Bearer {AccessToken}");
    }

    [TestMethod]
    public async Task Verify_ShouldPostTheCodeToTheFactorVerify_GivenAChallenge()
    {
        this.server.StubJson(Request.Create().WithPath("/factors/factor-1/verify").UsingPost(), """{ "access_token": "elevated-access-token" }""");
        var verified = await this.client.Verify(AccessToken, new MfaVerifyParams { FactorId = "factor-1", ChallengeId = "challenge-1", Code = "123456" }, this.options);
        using var scope = new AssertionScope();
        verified!.AccessToken.Should().Be("elevated-access-token");
        this.server.VerifySingleReceivedRequest().WithPath("/factors/factor-1/verify").WithExactJsonBody("code", "123456").WithExactJsonBody("challenge_id", "challenge-1");
    }

    [TestMethod]
    public async Task ChallengeAndVerify_ShouldChallengeThenVerifyWithTheChallengeId_GivenAFactor()
    {
        this.server.StubJson(Request.Create().WithPath("/factors/factor-1/challenge").UsingPost(), """{ "id": "challenge-1", "expires_at": 1700000000 }""");
        this.server.StubJson(Request.Create().WithPath("/factors/factor-1/verify").UsingPost(), """{ "access_token": "elevated-access-token" }""");
        var verified = await this.client.ChallengeAndVerify(AccessToken, new MfaChallengeAndVerifyParams { FactorId = "factor-1", Code = "123456" }, this.options);
        using var scope = new AssertionScope();
        verified!.AccessToken.Should().Be("elevated-access-token");
        this.server.VerifySingleReceivedRequestTo("/factors/factor-1/verify").WithExactJsonBody("challenge_id", "challenge-1").WithExactJsonBody("code", "123456");
    }

    [TestMethod]
    public async Task Unenroll_ShouldDeleteTheFactor_GivenAnAccessToken()
    {
        this.server.StubJson(Request.Create().WithPath("/factors/factor-1").UsingDelete(), """{ "id": "factor-1" }""");
        var response = await this.client.Unenroll(AccessToken, new MfaUnenrollParams { FactorId = "factor-1" }, this.options);
        using var scope = new AssertionScope();
        response!.Id.Should().Be("factor-1");
        this.server.VerifySingleReceivedRequest().WithPath("/factors/factor-1").WithMethod(HttpMethod.Delete).WithHeader("Authorization", $"Bearer {AccessToken}");
    }

    [TestMethod]
    public async Task ListFactors_ShouldGetTheUserAndSplitVerifiedTotpFactors_GivenAnAccessToken()
    {
        this.server.StubJson(Request.Create().WithPath("/user").UsingGet(), UserWithFactors);
        var factors = await this.client.ListFactors(AccessToken, this.options);
        using var scope = new AssertionScope();
        factors!.All.Should().HaveCount(2);
        factors.Totp.Should().ContainSingle().Which.Id.Should().Be("factor-totp");
        this.server.VerifySingleReceivedRequest().WithPath("/user").WithHeader("Authorization", $"Bearer {AccessToken}");
    }

    [TestMethod]
    public async Task ListFactors_ShouldListTheVerifiedWebAuthnFactors_GivenAnAccessToken()
    {
        this.server.StubJson(Request.Create().WithPath("/user").UsingGet(), UserWithWebAuthnFactors);
        var factors = await this.client.ListFactors(AccessToken, this.options);
        factors!.WebAuthn.Should().ContainSingle("only a verified WebAuthn factor can answer a challenge that raises the session to aal2")
            .Which.Id.Should().Be("factor-webauthn", "the pending WebAuthn factor and the verified TOTP factor are left out");
    }

    [TestMethod]
    public async Task ListFactors_ShouldReturnNull_GivenServerThatAnswersWithoutAUser()
    {
        this.server.StubJson(Request.Create().WithPath("/user").UsingGet(), "null");
        var factors = await this.client.ListFactors(AccessToken, this.options);
        factors.Should().BeNull("there is no user whose factors could be listed");
    }

    [TestMethod]
    public async Task GetAuthenticatorAssuranceLevel_ShouldRaiseTheNextLevel_GivenAVerifiedFactor()
    {
        this.server.StubJson(Request.Create().WithPath("/user").UsingGet(), UserWithFactors);
        var accessToken = AccessTokens.WithAssuranceLevel("aal1", "password");
        var level = await this.client.GetAuthenticatorAssuranceLevel(accessToken, this.options);
        using var scope = new AssertionScope();
        level!.CurrentLevel.Should().Be(AuthenticatorAssuranceLevel.aal1);
        level.NextLevel.Should().Be(AuthenticatorAssuranceLevel.aal2);
        level.CurrentAuthenticationMethods.Should().ContainSingle().Which.Method.Should().Be("password");
        this.server.VerifySingleReceivedRequest().WithPath("/user").WithHeader("Authorization", $"Bearer {accessToken}");
    }
}
