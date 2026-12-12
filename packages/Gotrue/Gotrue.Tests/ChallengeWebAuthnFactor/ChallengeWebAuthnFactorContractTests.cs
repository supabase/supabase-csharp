#region

using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using Supabase.Gotrue.Exceptions;
using Supabase.Gotrue.Interfaces;
using Supabase.TestSupport;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using static Supabase.Gotrue.Exceptions.FailureHint.Reason;

#endregion

namespace Gotrue.Tests.ChallengeWebAuthnFactor;

/// <summary>
///     Pins how ChallengeWebAuthnFactorAsync asks for the WebAuthn challenge of an MFA factor: the
///     POST /factors/{id}/challenge request it puts on the wire with the session bearer, how the challenge maps to the
///     result with its WebAuthn options passed through untouched, and the failures raised before and after the
///     request, all against a stubbed server.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ChallengeWebAuthnFactorContractTests
{
    private const string AccessToken = "an-access-token";
    private const string FactorId = "eb505b28-b3b5-4db1-b611-12e845eeaf43";
    private static readonly string ChallengePath = $"/factors/{FactorId}/challenge";
    private IGotrueClient<User, Session> client = null!;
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
    public async Task ChallengeWebAuthnFactorAsync_ShouldPostToTheFactorsChallengeWithTheSessionBearer()
    {
        this.SignIn();
        this.MockChallengeResponse(200, Fixture("creation_challenge.json"));
        await this.client.ChallengeWebAuthnFactorAsync(FactorId);
        this.server.VerifySingleReceivedRequest()
            .WithMethod(HttpMethod.Post)
            .WithPath(ChallengePath)
            .WithHeader("Authorization", $"Bearer {AccessToken}")
            .WithHeader("apikey", MockGotrueServer.ApiKey);
    }

    [TestMethod]
    public async Task ChallengeWebAuthnFactorAsync_ShouldReturnTheChallengeWithItsOptionsVerbatim()
    {
        this.SignIn();
        this.MockChallengeResponse(200, Fixture("creation_challenge.json"));
        var challenge = await this.client.ChallengeWebAuthnFactorAsync(FactorId);
        new { challenge.Id, challenge.Type, challenge.ExpiresAt, Options = challenge.Options.GetRawText() }.Should().Be(new
        {
            Id = Guid.Parse("64c24623-e24e-4c57-a75b-9107b0d4700d"),
            Type = "create",
            ExpiresAt = new DateTimeOffset(2026, 11, 3, 14, 50, 0, TimeSpan.Zero),
            Options = IssuedOptions(),
        },
            "the server answers {id, expires_at in unix seconds, webauthn: {type, credential_options}}, and the options are W3C JSON for the platform's WebAuthn API (supabase/auth challengeWebAuthnFactor)");
    }

    [TestMethod]
    public async Task ChallengeWebAuthnFactorAsync_ShouldThrow_GivenFactorThatIsNotWebAuthn()
    {
        this.SignIn();
        this.MockChallengeResponse(200, Fixture("totp_challenge.json"));
        var challenging = () => this.client.ChallengeWebAuthnFactorAsync(FactorId);
        await challenging.Should().ThrowAsync<GotrueException>().WithMessage("The auth server returned no WebAuthn challenge.",
            "the challenge of a TOTP or phone factor carries no webauthn member, so there is nothing to hand to the platform");
    }

    [TestMethod]
    [DataRow("challenge_without_type.json")]
    [DataRow("challenge_without_options.json")]
    public async Task ChallengeWebAuthnFactorAsync_ShouldThrow_GivenChallengeMissingWhatTheCeremonyNeeds(string fixture)
    {
        this.SignIn();
        this.MockChallengeResponse(200, Fixture(fixture));
        var challenging = () => this.client.ChallengeWebAuthnFactorAsync(FactorId);
        await challenging.Should().ThrowAsync<GotrueException>().WithMessage("The auth server returned no WebAuthn challenge.",
            "without the ceremony type or the options object the caller has nothing to run and nothing to verify");
    }

    [TestMethod]
    public async Task ChallengeWebAuthnFactorAsync_ShouldReturnTheTypeAsSent_GivenCeremonyTheSdkDoesNotKnow()
    {
        this.SignIn();
        this.MockChallengeResponse(200, Fixture("challenge_of_unknown_ceremony.json"));
        var challenge = await this.client.ChallengeWebAuthnFactorAsync(FactorId);
        challenge.Type.Should().Be("a-later-ceremony", "a ceremony the server adds later reaches the caller as sent, and comes back to the server on verify");
    }

    [TestMethod]
    public async Task ChallengeWebAuthnFactorAsync_ShouldThrow_GivenSuccessWithoutAChallenge()
    {
        this.SignIn();
        this.MockChallengeResponse(200, "null");
        var challenging = () => this.client.ChallengeWebAuthnFactorAsync(FactorId);
        await challenging.Should().ThrowAsync<GotrueException>().WithMessage("The auth server returned no WebAuthn challenge.",
            "a successful answer always carries the challenge, so its absence is a server failure");
    }

    [TestMethod]
    [DataRow(404, "factor_not_found_error.json", "mfa_factor_not_found")]
    [DataRow(422, "verify_not_enabled_error.json", "mfa_webauthn_verify_not_enabled")]
    public async Task ChallengeWebAuthnFactorAsync_ShouldThrowTheServersErrorCode_GivenFactorThatCannotBeChallenged(int statusCode, string fixture, string errorCode)
    {
        this.SignIn();
        this.MockChallengeResponse(statusCode, Fixture(fixture));
        var challenging = () => this.client.ChallengeWebAuthnFactorAsync(FactorId);
        (await challenging.Should().ThrowAsync<GotrueException>()).Which.ErrorCode.Should().Be(errorCode,
            "a factor the user does not have, and every WebAuthn factor when its verification is off, are refused a challenge (supabase/auth ChallengeFactor)");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("not-a-uuid")]
    [DataRow("eb505b28b3b54db1b61112e845eeaf43")]
    [DataRow("x/../../factors/eb505b28-b3b5-4db1-b611-12e845eeaf43")]
    public async Task ChallengeWebAuthnFactorAsync_ShouldThrowArgument_GivenFactorIdThatIsNotCanonicalUuid(string factorId)
    {
        this.SignIn();
        var challenging = () => this.client.ChallengeWebAuthnFactorAsync(factorId);
        await challenging.Should().ThrowExactlyAsync<ArgumentException>()
            .WithParameterName("factorId", "a factor id that is not a UUID could name another route");
    }

    [TestMethod]
    public async Task ChallengeWebAuthnFactorAsync_ShouldThrowArgumentNull_GivenNullFactorId()
    {
        this.SignIn();
        var challenging = () => this.client.ChallengeWebAuthnFactorAsync(null!);
        await challenging.Should().ThrowExactlyAsync<ArgumentNullException>().WithParameterName("factorId");
    }

    [TestMethod]
    public async Task ChallengeWebAuthnFactorAsync_ShouldNotSendARequest_GivenFactorIdThatIsNotCanonicalUuid()
    {
        this.SignIn();
        var challenging = () => this.client.ChallengeWebAuthnFactorAsync("not-a-uuid");
        await challenging.Should().ThrowAsync<ArgumentException>();
        this.server.CountReceivedRequests().Should().Be(0, "argument misuse is detected before the wire");
    }

    [TestMethod]
    public async Task ChallengeWebAuthnFactorAsync_ShouldThrowNoSessionFound_GivenNoSession()
    {
        var challenging = () => this.client.ChallengeWebAuthnFactorAsync(FactorId);
        (await challenging.Should().ThrowAsync<GotrueException>().WithMessage("A valid session is required.")).Which.Reason.Should().Be(NoSessionFound,
            "POST /factors/{id}/challenge requires the signed-in user's access token");
    }

    [TestMethod]
    public async Task ChallengeWebAuthnFactorAsync_ShouldNotSendARequest_GivenNoSession()
    {
        var challenging = () => this.client.ChallengeWebAuthnFactorAsync(FactorId);
        await challenging.Should().ThrowAsync<GotrueException>();
        this.server.CountReceivedRequests().Should().Be(0, "the missing session is detected before the wire");
    }

    [TestMethod]
    public async Task ChallengeWebAuthnFactorAsync_ShouldCancelTheRequest_GivenCancelledToken()
    {
        this.SignIn();
        this.MockChallengeResponse(200, Fixture("creation_challenge.json"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var challenging = () => this.client.ChallengeWebAuthnFactorAsync(FactorId, cancellation.Token);
        await challenging.Should().ThrowAsync<OperationCanceledException>("the cancellation token reaches the HTTP call");
    }

    [TestMethod]
    public void ChallengeWebAuthnFactorAsync_ShouldComplete_GivenCallerBlockingOnContextThatNeverRunsContinuations()
    {
        this.SignIn();
        this.MockChallengeResponse(200, Fixture("creation_challenge.json"));
        BlockingCaller.Completes(() => this.client.ChallengeWebAuthnFactorAsync(FactorId)).Should().BeTrue(
            "a library must not resume on the caller's context: a UI thread blocking on the task would deadlock");
    }

    private static string IssuedOptions()
    {
        using var issued = JsonDocument.Parse(Fixture("creation_challenge.json"));
        return issued.RootElement.GetProperty("webauthn").GetProperty("credential_options").GetRawText();
    }

    private void SignIn()
    {
        var persistence = SessionPersistenceSubstitute.Tracking();
        persistence.SaveSession(new Session { AccessToken = AccessToken, RefreshToken = "a-refresh-token", ExpiresIn = 3600, User = new User { Id = "user-id-123" } });
        this.client.SetPersistence(persistence);
        this.client.LoadSession();
    }

    private void MockChallengeResponse(int statusCode, string body) =>
        this.server
            .Given(Request.Create().WithPath(ChallengePath).UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(statusCode)
                .WithHeader("Content-Type", "application/json")
                .WithBody(body));

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ChallengeWebAuthnFactor", "Data", name));
}
