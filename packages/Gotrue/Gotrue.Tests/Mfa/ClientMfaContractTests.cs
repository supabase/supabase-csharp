#region

using System.Net.Http;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue.Mfa;
using WireMock.RequestBuilders;

#endregion

namespace Gotrue.Tests.Mfa;

/// <summary>
///     The multi-factor operations of <c>Client</c> send the request their endpoint expects with the session's access
///     token and return or adopt what the server answered.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ClientMfaContractTests
{
    private const string VerifiedSession =
        """{ "access_token": "elevated-access-token", "refresh_token": "elevated-refresh-token", "token_type": "bearer", "expires_in": 3600 }""";

    private const string SessionWithWebAuthnFactors =
        """
        { "access_token": "an-access-token", "refresh_token": "a-refresh-token", "token_type": "bearer", "expires_in": 3600, "user": { "id": "user-1", "factors": [
          { "id": "factor-totp", "factor_type": "totp", "status": "verified" },
          { "id": "factor-webauthn-pending", "factor_type": "webauthn", "status": "unverified" },
          { "id": "factor-webauthn", "factor_type": "webauthn", "status": "verified" } ] } }
        """;

    private const string SessionWithNullFactors =
        """
        { "access_token": "an-access-token", "refresh_token": "a-refresh-token", "token_type": "bearer", "expires_in": 3600, "user": { "id": "user-1", "factors": null } }
        """;

    private MockGotrueServer server = null!;

    [TestInitialize]
    public void TestInitialize() => this.server = new MockGotrueServer();

    [TestCleanup]
    public void TestCleanup() => this.server.Dispose();

    [TestMethod]
    public async Task Enroll_ShouldPostTheFactorToFactors_GivenASession()
    {
        var client = await SignedInClients.Create(this.server);
        this.server.StubJson(Request.Create().WithPath("/factors").UsingPost(), """{ "id": "factor-1", "type": "totp", "friendly_name": "phone" }""");
        var enrollment = await client.Enroll(new MfaEnrollParams { FactorType = "totp", Issuer = "Supabase", FriendlyName = "phone" });
        using var scope = new AssertionScope();
        enrollment!.Id.Should().Be("factor-1");
        this.server.VerifySingleReceivedRequestTo("/factors").WithExactJsonBody("factor_type", "totp").WithHeader("Authorization", $"Bearer {SignedInClients.AccessToken}");
    }

    [TestMethod]
    public async Task Challenge_ShouldPostToTheFactorChallenge_GivenASession()
    {
        var client = await SignedInClients.Create(this.server);
        this.server.StubJson(Request.Create().WithPath("/factors/factor-1/challenge").UsingPost(), """{ "id": "challenge-1", "expires_at": 1700000000 }""");
        var challenge = await client.Challenge(new MfaChallengeParams { FactorId = "factor-1" });
        using var scope = new AssertionScope();
        challenge!.Id.Should().Be("challenge-1");
        this.server.VerifySingleReceivedRequestTo("/factors/factor-1/challenge").WithHeader("Authorization", $"Bearer {SignedInClients.AccessToken}");
    }

    [TestMethod]
    public async Task Verify_ShouldPostTheCodeAndAdoptTheElevatedSession_GivenAChallenge()
    {
        var client = await SignedInClients.Create(this.server);
        this.server.StubJson(Request.Create().WithPath("/factors/factor-1/verify").UsingPost(), VerifiedSession);
        var session = await client.Verify(new MfaVerifyParams { FactorId = "factor-1", ChallengeId = "challenge-1", Code = "123456" });
        using var scope = new AssertionScope();
        session!.AccessToken.Should().Be("elevated-access-token");
        client.CurrentSession.Should().BeSameAs(session);
        this.server.VerifySingleReceivedRequestTo("/factors/factor-1/verify").WithExactJsonBody("code", "123456").WithExactJsonBody("challenge_id", "challenge-1");
    }

    [TestMethod]
    public async Task ChallengeAndVerify_ShouldChallengeThenVerifyWithTheChallengeId_GivenAFactor()
    {
        var client = await SignedInClients.Create(this.server);
        this.server.StubJson(Request.Create().WithPath("/factors/factor-1/challenge").UsingPost(), """{ "id": "challenge-1", "expires_at": 1700000000 }""");
        this.server.StubJson(Request.Create().WithPath("/factors/factor-1/verify").UsingPost(), VerifiedSession);
        var session = await client.ChallengeAndVerify(new MfaChallengeAndVerifyParams { FactorId = "factor-1", Code = "123456" });
        using var scope = new AssertionScope();
        session!.AccessToken.Should().Be("elevated-access-token");
        this.server.VerifySingleReceivedRequestTo("/factors/factor-1/verify").WithExactJsonBody("challenge_id", "challenge-1").WithExactJsonBody("code", "123456");
    }

    [TestMethod]
    public async Task Unenroll_ShouldDeleteTheFactor_GivenASession()
    {
        var client = await SignedInClients.Create(this.server);
        this.server.StubJson(Request.Create().WithPath("/factors/factor-1").UsingDelete(), """{ "id": "factor-1" }""");
        var response = await client.Unenroll(new MfaUnenrollParams { FactorId = "factor-1" });
        using var scope = new AssertionScope();
        response!.Id.Should().Be("factor-1");
        this.server.VerifySingleReceivedRequestTo("/factors/factor-1").WithMethod(HttpMethod.Delete).WithHeader("Authorization", $"Bearer {SignedInClients.AccessToken}");
    }

    [TestMethod]
    public async Task ListFactors_ShouldListTheVerifiedWebAuthnFactors_GivenASession()
    {
        this.server.StubJson(Request.Create().WithPath("/token").UsingPost(), SessionWithWebAuthnFactors);
        var client = TestClients.Against(this.server);
        await client.SignInWithPassword("signed-in@example.com", "password");
        var factors = await client.ListFactors();
        factors!.WebAuthn.Should().ContainSingle("only a verified WebAuthn factor can answer a challenge that raises the session to aal2")
            .Which.Id.Should().Be("factor-webauthn", "the pending WebAuthn factor and the verified TOTP factor are left out");
    }

    [TestMethod]
    public async Task ListFactors_ShouldListNoVerifiedFactors_GivenUserWhoseFactorsAreNull()
    {
        this.server.StubJson(Request.Create().WithPath("/token").UsingPost(), SessionWithNullFactors);
        var client = TestClients.Against(this.server);
        await client.SignInWithPassword("signed-in@example.com", "password");
        var factors = await client.ListFactors();
        using var scope = new AssertionScope();
        factors!.All.Should().BeEmpty("a null factor list reads as no factors");
        factors.Totp.Should().BeEmpty("a user without factors has no verified TOTP factor");
        factors.WebAuthn.Should().BeEmpty("a user without factors has no verified WebAuthn factor");
    }
}
