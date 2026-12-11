#region

using System;
using System.Net.Http;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;
using Supabase.Gotrue.Mfa;
using Supabase.TestSupport;
using WireMock.Matchers;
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

    private const string AnotherUsersSession =
        """{ "access_token": "another-users-access-token", "refresh_token": "another-users-refresh-token", "token_type": "bearer", "expires_in": 3600 }""";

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
        client.CurrentSession!.AccessToken.Should().Be("elevated-access-token", "the aal2 session replaces the current one");
        this.server.VerifySingleReceivedRequestTo("/factors/factor-1/verify").WithExactJsonBody("challenge_id", "challenge-1").WithExactJsonBody("code", "123456");
    }

    [TestMethod]
    public async Task Verify_ShouldLeaveTheUserSignedOut_GivenSignOutWhileVerifying()
    {
        var client = await this.SignOutWhileVerifying(signedIn => signedIn.Verify(new MfaVerifyParams { FactorId = "factor-1", ChallengeId = "challenge-1", Code = "123456" }));
        client.CurrentSession.Should().BeNull("the user signed out before the answer arrived, and a late answer must not sign them back in");
    }

    [TestMethod]
    public async Task ChallengeAndVerify_ShouldLeaveTheUserSignedOut_GivenSignOutWhileVerifying()
    {
        var client = await this.SignOutWhileVerifying(signedIn => signedIn.ChallengeAndVerify(new MfaChallengeAndVerifyParams { FactorId = "factor-1", Code = "123456" }));
        client.CurrentSession.Should().BeNull("the user signed out before the answer arrived, and a late answer must not sign them back in");
    }

    [TestMethod]
    public async Task ChallengeAndVerify_ShouldVerifyWithTheOriginalToken_GivenAnotherSignInWhileChallenging()
    {
        var held = new HeldRequestHandler("/factors/factor-1/challenge");
        using var http = new HttpClient(held);
        var client = await SignedInClients.Create(this.server, http);
        this.server.StubJson(Request.Create().WithPath("/factors/factor-1/challenge").UsingPost(), """{ "id": "challenge-1", "expires_at": 1700000000 }""");
        this.server.StubJson(Request.Create().WithPath("/factors/factor-1/verify").UsingPost(), VerifiedSession);
        this.server.StubJson(
            Request.Create().WithPath("/token").WithParam("grant_type", "password").WithBody(new WildcardMatcher("*another@example.com*")).UsingPost(), AnotherUsersSession);
        var verifying = client.ChallengeAndVerify(new MfaChallengeAndVerifyParams { FactorId = "factor-1", Code = "123456" });
        await held.ReleaseAfter(() => client.SignInWithPassword("another@example.com", "a-password"));
        await verifying;
        using var scope = new AssertionScope();
        this.server.VerifySingleReceivedRequestTo("/factors/factor-1/verify").WithHeader("Authorization", $"Bearer {SignedInClients.AccessToken}");
        client.CurrentSession!.AccessToken.Should().Be("another-users-access-token", "the answer belongs to the user who started the challenge, not the one who signed in since");
    }

    [TestMethod]
    public async Task Verify_ShouldComplete_GivenCallerBlockingOnContextThatNeverRunsContinuations()
    {
        var client = await SignedInClients.Create(this.server);
        this.server.StubJson(Request.Create().WithPath("/factors/factor-1/verify").UsingPost(), VerifiedSession);
        BlockingCaller.Completes(() => client.Verify(new MfaVerifyParams { FactorId = "factor-1", ChallengeId = "challenge-1", Code = "123456" })).Should().BeTrue(
            "a library must not resume on the caller's context: a UI thread blocking on the task would deadlock");
    }

    [TestMethod]
    public async Task Verify_ShouldComplete_GivenBlockingCallerAndSessionStoreThatSavesAsynchronously()
    {
        var client = await this.ClientAnsweringSynchronously();
        BlockingCaller.Completes(() => client.Verify(new MfaVerifyParams { FactorId = "factor-1", ChallengeId = "challenge-1", Code = "123456" })).Should().BeTrue(
            "storing the session must not resume on the caller's context, even when the answer arrived without leaving it");
    }

    [TestMethod]
    public async Task ChallengeAndVerify_ShouldComplete_GivenBlockingCallerAndSessionStoreThatSavesAsynchronously()
    {
        var client = await this.ClientAnsweringSynchronously();
        BlockingCaller.Completes(() => client.ChallengeAndVerify(new MfaChallengeAndVerifyParams { FactorId = "factor-1", Code = "123456" })).Should().BeTrue(
            "storing the session must not resume on the caller's context, even when the answer arrived without leaving it");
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

    private async Task<IGotrueClient<User, Session>> ClientAnsweringSynchronously()
    {
        var client = await SignedInClients.Create(this.server, new HttpClient(new SynchronousAnswerHandler(VerifiedSession)));
        client.SetPersistence(SessionPersistenceSubstitute.SavingLater());
        return client;
    }

    private async Task<IGotrueClient<User, Session>> SignOutWhileVerifying(Func<IGotrueClient<User, Session>, Task> verify)
    {
        var held = new HeldRequestHandler("/factors/factor-1/verify");
        using var http = new HttpClient(held);
        var client = await SignedInClients.Create(this.server, http);
        this.server.StubJson(Request.Create().WithPath("/factors/factor-1/challenge").UsingPost(), """{ "id": "challenge-1", "expires_at": 1700000000 }""");
        this.server.StubJson(Request.Create().WithPath("/factors/factor-1/verify").UsingPost(), VerifiedSession);
        this.server.StubLogout();
        var verifying = verify(client);
        await held.ReleaseAfter(() => client.SignOut());
        await verifying;
        return client;
    }
}
