#region

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Supabase.Gotrue;
using Supabase.Gotrue.Common;
using Supabase.Gotrue.Exceptions;
using Supabase.Gotrue.Interfaces;
using Supabase.TestSupport;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using static Supabase.Gotrue.Constants.AuthState;
using static Supabase.Gotrue.Exceptions.FailureHint.Reason;

#endregion

namespace Gotrue.Tests.VerifyWebAuthnFactor;

/// <summary>
///     Pins how VerifyWebAuthnFactorAsync completes the WebAuthn challenge of an MFA factor: the
///     POST /factors/{id}/verify request it puts on the wire, the aal2 session it stores, persists and announces, and
///     the failures raised before and after the request, all against a stubbed server.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class VerifyWebAuthnFactorContractTests
{
    private const string AccessToken = "an-access-token";
    private const string VerifiedAccessToken = "an-aal2-access-token";
    private const string Ceremony = "create";
    private const string FactorId = "eb505b28-b3b5-4db1-b611-12e845eeaf43";
    private static readonly Guid ChallengeId = Guid.Parse("64c24623-e24e-4c57-a75b-9107b0d4700d");
    private static readonly WebAuthnFactorChallenge Challenge = new() { Id = ChallengeId, Type = Ceremony };
    private static readonly string VerifyPath = $"/factors/{FactorId}/verify";
    private static readonly JsonElement Credential = JsonDocument.Parse(Fixture("credential.json")).RootElement;
    private IGotrueClient<User, Session> client = null!;
    private IGotrueSessionPersistence<Session> persistence = null!;
    private MockGotrueServer server = null!;

    [TestInitialize]
    public void TestInitializer()
    {
        this.server = new MockGotrueServer();
        this.client = TestClients.Against(this.server);
    }

    [TestCleanup]
    public void TestCleanup() => this.server.Dispose();

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldPostToTheFactorsVerifyWithTheSessionBearer()
    {
        this.SignIn();
        this.MockVerifyResponse(200, Fixture("verified_session.json"));
        await this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential);
        this.server.VerifySingleReceivedRequest()
            .WithMethod(HttpMethod.Post)
            .WithPath(VerifyPath)
            .WithHeader("Authorization", $"Bearer {AccessToken}")
            .WithHeader("apikey", MockGotrueServer.ApiKey);
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldReturnTheVerifiedSession_GivenAcceptedCredential()
    {
        this.SignIn();
        this.MockVerifyResponse(200, Fixture("verified_session.json"));
        var session = await this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential);
        using (new AssertionScope())
        {
            session.AccessToken.Should().Be(VerifiedAccessToken, "the server answers with an aal2 AccessTokenResponse (supabase/auth verifyWebAuthnFactor)");
            session.RefreshToken.Should().Be("an-aal2-refresh-token", "the refresh token of the aal2 session comes with it");
            session.User!.Id.Should().Be("11111111-1111-1111-1111-111111111111", "the answer carries the verified user");
        }
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldReplaceTheCurrentSession_GivenAcceptedCredential()
    {
        this.SignIn();
        this.MockVerifyResponse(200, Fixture("verified_session.json"));
        var session = await this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential);
        this.client.CurrentSession.Should().BeSameAs(session, "the aal2 session replaces the aal1 one, as a verified TOTP code does");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldPersistTheVerifiedSession_GivenAcceptedCredential()
    {
        this.SignIn();
        this.MockVerifyResponse(200, Fixture("verified_session.json"));
        await this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential);
        (await this.persistence.LoadSessionAsync())!.AccessToken.Should().Be(VerifiedAccessToken, "the aal2 session survives a restart like any other session");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldAnnounceUserUpdatedThenMfaChallengeVerified_GivenAcceptedCredential()
    {
        this.SignIn();
        var stateChanges = new List<Constants.AuthState>();
        this.client.AddStateChangedListener((_, state) => stateChanges.Add(state));
        this.MockVerifyResponse(200, Fixture("verified_session.json"));
        await this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential);
        stateChanges.Should().Equal(new[] { UserUpdated, MfaChallengeVerified }, "listeners learn about a WebAuthn credential exactly as about a verified TOTP code");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldThrowMfaChallengeUnverified_GivenNullBody()
    {
        this.SignIn();
        this.MockVerifyResponse(200, "null");
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential);
        (await verifying.Should().ThrowAsync<GotrueException>().WithMessage("Could not verify MFA.")).Which.Reason.Should().Be(MfaChallengeUnverified,
            "a 200 answer must carry the aal2 session");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldThrowMfaChallengeUnverified_GivenSessionWithoutAccessToken()
    {
        this.SignIn();
        this.MockVerifyResponse(200, Fixture("session_without_access_token.json"));
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential);
        (await verifying.Should().ThrowAsync<GotrueException>()).Which.Reason.Should().Be(MfaChallengeUnverified,
            "a session without an access token cannot stand for the verified user");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldKeepTheCurrentSession_GivenSessionWithoutAccessToken()
    {
        this.SignIn();
        this.MockVerifyResponse(200, Fixture("session_without_access_token.json"));
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential);
        await verifying.Should().ThrowAsync<GotrueException>();
        this.client.CurrentSession!.AccessToken.Should().Be(AccessToken, "an unusable answer must not replace the signed-in session");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldThrowMfaChallengeUnverified_GivenExpiredChallenge()
    {
        this.SignIn();
        this.MockVerifyResponse(422, Fixture("challenge_expired_error.json"));
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential);
        (await verifying.Should().ThrowAsync<GotrueException>()).Which.Should().Match<GotrueException>(rejection =>
                rejection.ErrorCode == "mfa_challenge_expired" && rejection.Reason == MfaChallengeUnverified,
            "a challenge answered after its expiry is deleted and refused with 422 mfa_challenge_expired (supabase/auth validateChallenge)");
    }

    [TestMethod]
    [DataRow(400, "invalid_credential_error.json", "validation_failed")]
    [DataRow(422, "challenge_not_found_error.json", "mfa_factor_not_found")]
    [DataRow(404, "factor_not_found_error.json", "mfa_factor_not_found")]
    public async Task VerifyWebAuthnFactorAsync_ShouldThrowTheServersErrorCode_GivenRefusedVerification(int statusCode, string fixture, string errorCode)
    {
        this.SignIn();
        this.MockVerifyResponse(statusCode, Fixture(fixture));
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential);
        (await verifying.Should().ThrowAsync<GotrueException>()).Which.ErrorCode.Should().Be(errorCode,
            "the server judges the credential, the challenge and the factor (supabase/auth VerifyFactor)");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldKeepTheCurrentSession_GivenRefusedCredential()
    {
        this.SignIn();
        this.MockVerifyResponse(400, Fixture("invalid_credential_error.json"));
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential);
        await verifying.Should().ThrowAsync<GotrueException>();
        this.client.CurrentSession!.AccessToken.Should().Be(AccessToken, "a refusal is surfaced, never acted on locally, as with a TOTP verification");
    }

    [TestMethod]
    [DataRow("[]")]
    [DataRow("\"a-credential\"")]
    [DataRow("null")]
    public async Task VerifyWebAuthnFactorAsync_ShouldThrowArgumentException_GivenCredentialThatIsNotAnObject(string json)
    {
        this.SignIn();
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, JsonDocument.Parse(json).RootElement);
        (await verifying.Should().ThrowAsync<ArgumentException>().WithMessage("The WebAuthn credential must be a JSON object.*")).Which.ParamName.Should().Be("credential",
            "a WebAuthn credential is a RegistrationResponseJSON or AuthenticationResponseJSON object (W3C WebAuthn Level 3)");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldThrowArgumentException_GivenDefaultCredential()
    {
        this.SignIn();
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, default);
        (await verifying.Should().ThrowAsync<ArgumentException>()).Which.ParamName.Should().Be("credential",
            "a JsonElement that was never assigned holds no credential");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldThrowArgumentNull_GivenNullChallenge()
    {
        this.SignIn();
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(FactorId, null!, Credential);
        await verifying.Should().ThrowExactlyAsync<ArgumentNullException>()
            .WithParameterName("challenge", "the verification names the challenge the credential answers");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("not-a-uuid")]
    [DataRow("eb505b28b3b54db1b61112e845eeaf43")]
    [DataRow("x/../../factors/eb505b28-b3b5-4db1-b611-12e845eeaf43")]
    public async Task VerifyWebAuthnFactorAsync_ShouldThrowArgument_GivenFactorIdThatIsNotCanonicalUuid(string factorId)
    {
        this.SignIn();
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(factorId, Challenge, Credential);
        await verifying.Should().ThrowExactlyAsync<ArgumentException>()
            .WithParameterName("factorId", "a factor id that is not a UUID could name another route");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldThrowArgumentNull_GivenNullFactorId()
    {
        this.SignIn();
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(null!, Challenge, Credential);
        await verifying.Should().ThrowExactlyAsync<ArgumentNullException>().WithParameterName("factorId");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldNotSendARequest_GivenCredentialThatIsNotAnObject()
    {
        this.SignIn();
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, default);
        await verifying.Should().ThrowAsync<ArgumentException>();
        this.server.CountReceivedRequests().Should().Be(0, "argument misuse is detected before the wire");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldThrowNoSessionFound_GivenNoSession()
    {
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential);
        (await verifying.Should().ThrowAsync<GotrueException>().WithMessage("A valid session is required.")).Which.Reason.Should().Be(NoSessionFound,
            "POST /factors/{id}/verify requires the signed-in user's access token");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldThrowNoSessionFound_GivenSessionWithoutAccessToken()
    {
        this.SignIn(session: new Session { RefreshToken = "a-refresh-token", ExpiresIn = 3600 });
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential);
        (await verifying.Should().ThrowAsync<GotrueException>()).Which.Reason.Should().Be(NoSessionFound,
            "POST /factors/{id}/verify requires the signed-in user's access token");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldNotSendARequest_GivenNoSession()
    {
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential);
        await verifying.Should().ThrowAsync<GotrueException>();
        this.server.CountReceivedRequests().Should().Be(0, "the missing session is detected before the wire");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldCancelTheRequest_GivenCancelledToken()
    {
        this.SignIn();
        this.MockVerifyResponse(200, Fixture("verified_session.json"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var verifying = () => this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential, cancellation.Token);
        await verifying.Should().ThrowAsync<OperationCanceledException>("the cancellation token reaches the HTTP call");
    }

    [TestMethod]
    public void VerifyWebAuthnFactorAsync_ShouldComplete_GivenCallerBlockingOnContextThatNeverRunsContinuations()
    {
        this.SignIn();
        this.MockVerifyResponse(200, Fixture("verified_session.json"));
        BlockingCaller.Completes(() => this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential)).Should().BeTrue(
            "a library must not resume on the caller's context: a UI thread blocking on the task would deadlock");
    }

    [TestMethod]
    public void VerifyWebAuthnFactorAsync_ShouldComplete_GivenBlockingCallerAndSessionStoreThatSavesAsynchronously()
    {
        var synchronousClient = this.ClientAnsweringSynchronously();
        this.SignIn(synchronousClient);
        this.persistence.SaveSessionAsync(Arg.Any<Session>(), Arg.Any<CancellationToken>()).Returns(_ => SaveLater());
        BlockingCaller.Completes(() => synchronousClient.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential)).Should().BeTrue(
            "storing the session must not resume on the caller's context, even when the answer arrived without leaving it");
    }

    [TestMethod]
    public void VerifyWebAuthnFactorAsync_ShouldComplete_GivenBlockingCallerAndSessionStoreThatSavesOnlyTheLastWriteAsynchronously()
    {
        var synchronousClient = this.ClientAnsweringSynchronously();
        this.SignIn(synchronousClient);
        this.persistence.SaveSessionAsync(Arg.Any<Session>(), Arg.Any<CancellationToken>()).Returns(_ => Task.CompletedTask, _ => SaveLater());
        BlockingCaller.Completes(() => synchronousClient.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential)).Should().BeTrue(
            "announcing the verification must not resume on the caller's context, even when every earlier step stayed on it");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldLeaveTheUserSignedOut_GivenSignOutWhileVerifying()
    {
        this.server.StubLogout();
        await this.VerifyWhile(() => this.client.SignOut());
        this.client.CurrentSession.Should().BeNull("the user signed out before the answer arrived, and a late answer must not sign them back in");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldKeepTheOtherUsersSession_GivenAnotherSignInWhileVerifying()
    {
        this.server.StubJson(Request.Create().WithPath("/token").WithParam("grant_type", "password").UsingPost(),
            """{ "access_token": "another-users-access-token", "refresh_token": "another-users-refresh-token", "token_type": "bearer", "expires_in": 3600 }""");
        await this.VerifyWhile(() => this.client.SignInWithPassword("another@example.com", "a-password"));
        this.client.CurrentSession!.AccessToken.Should().Be("another-users-access-token", "a late answer for the previous user must not replace the user who signed in since");
    }

    private async Task VerifyWhile(Func<Task> meanwhile)
    {
        var held = new HeldRequestHandler(VerifyPath);
        using var http = new HttpClient(held);
        this.client = TestClients.Against(this.server, httpClient: http);
        this.SignIn();
        this.MockVerifyResponse(200, Fixture("verified_session.json"));
        var verifying = this.client.VerifyWebAuthnFactorAsync(FactorId, Challenge, Credential);
        await held.ReleaseAfter(meanwhile);
        await verifying;
    }

    private void SignIn(IGotrueClient<User, Session>? signingIn = null, Session? session = null)
    {
        signingIn ??= this.client;
        session ??= new Session { AccessToken = AccessToken, RefreshToken = "a-refresh-token", ExpiresIn = 3600, User = new User { Id = "11111111-1111-1111-1111-111111111111" } };
        this.persistence = SessionPersistenceSubstitute.Tracking();
        this.persistence.SaveSession(session);
        signingIn.SetPersistence(this.persistence);
        signingIn.LoadSession();
    }

    private IGotrueClient<User, Session> ClientAnsweringSynchronously() =>
        TestClients.Against(this.server, httpClient: new HttpClient(new SynchronousAnswerHandler(Fixture("verified_session.json"))));

    private static async Task SaveLater() => await Task.Delay(TimeSpan.FromMilliseconds(10)).ConfigureAwait(false);

    private void MockVerifyResponse(int statusCode, string body) =>
        this.server
            .Given(Request.Create().WithPath(VerifyPath).UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(statusCode)
                .WithHeader("Content-Type", "application/json")
                .WithBody(body));

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VerifyWebAuthnFactor", "Data", name));
}
