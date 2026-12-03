#region

using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using WireMock.RequestBuilders;
using static Supabase.Gotrue.Constants;

#endregion

namespace Gotrue.Tests.Authentication;

/// <summary>
///     The sign-in, anonymous and verification entry points of <c>Client</c> send the request their endpoint expects and
///     hand back what the server returned.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ClientSignInFlowsContractTests
{
    private MockGotrueServer server = null!;

    [TestInitialize]
    public void TestInitialize() => this.server = new MockGotrueServer();

    [TestCleanup]
    public void TestCleanup() => this.server.Dispose();

    [TestMethod]
    public async Task SignIn_ShouldPostTheEmailToMagicLink_GivenAnEmail()
    {
        this.server.StubJson(Request.Create().WithPath("/magiclink").UsingPost(), "{}");
        (await TestClients.Against(this.server).SignIn("magic@example.com")).Should().BeTrue();
        this.server.VerifySingleReceivedRequest().WithPath("/magiclink").WithExactJsonBody("email", "magic@example.com");
    }

    [TestMethod]
    public async Task SignInWithIdToken_ShouldPostTheTokenAndAdoptTheSession_GivenAProvider()
    {
        this.server.StubJson(Request.Create().WithPath("/token").UsingPost(), SignedInClients.SessionJson);
        var client = TestClients.Against(this.server);
        var session = await client.SignInWithIdToken(Provider.Google, "the-id-token");
        using var scope = new AssertionScope();
        session!.AccessToken.Should().Be(SignedInClients.AccessToken);
        client.CurrentSession!.AccessToken.Should().Be(SignedInClients.AccessToken);
        this.server.VerifySingleReceivedRequest().WithQueryParam("grant_type", "id_token").WithExactJsonBody("provider", "google").WithExactJsonBody("id_token", "the-id-token");
    }

    [TestMethod]
    public async Task SignInWithOtp_ShouldPostThePhoneToOtp_GivenPhoneOptions()
    {
        this.server.StubJson(Request.Create().WithPath("/otp").UsingPost(), "{}");
        var state = await TestClients.Against(this.server).SignInWithOtp(new SignInWithPasswordlessPhoneOptions("+15555550123"));
        using var scope = new AssertionScope();
        state.PKCEVerifier.Should().BeNull();
        this.server.VerifySingleReceivedRequest().WithPath("/otp").WithExactJsonBody("phone", "+15555550123").WithExactJsonBody("channel", "sms");
    }

    [TestMethod]
    public async Task SignIn_ShouldPostThePhoneToOtpWithoutSession_GivenPhoneAndNoPassword()
    {
        this.server.StubJson(Request.Create().WithPath("/otp").UsingPost(), "{}");
        var session = await TestClients.Against(this.server).SignIn(SignInType.Phone, "+15555550123");
        using var scope = new AssertionScope();
        session.Should().BeNull();
        this.server.VerifySingleReceivedRequest().WithPath("/otp").WithExactJsonBody("phone", "+15555550123");
    }

    [TestMethod]
    public async Task SignIn_ShouldRefreshTheCurrentSession_GivenARefreshToken()
    {
        var client = await SignedInClients.Create(this.server);
        this.server.StubJson(Request.Create().WithPath("/token").WithParam("grant_type", "refresh_token").UsingPost(), SignedInClients.SessionJson.Replace("signed-in-refresh-token", "rotated-refresh-token"));
        var session = await client.SignIn(SignInType.RefreshToken, "presented-refresh-token");
        using var scope = new AssertionScope();
        session!.RefreshToken.Should().Be("rotated-refresh-token");
        this.server.VerifyLastReceivedRequestTo("/token").WithMethod(System.Net.Http.HttpMethod.Post).WithQueryParam("grant_type", "refresh_token")
            .WithExactJsonBody("refresh_token", "presented-refresh-token").WithHeader("Authorization", $"Bearer {SignedInClients.AccessToken}");
    }

    [TestMethod]
    public async Task SignInAnonymously_ShouldPostToSignUpAndAdoptTheSession_GivenNoOptions()
    {
        this.server.StubJson(Request.Create().WithPath("/signup").UsingPost(), SignedInClients.SessionJson);
        var client = TestClients.Against(this.server);
        var session = await client.SignInAnonymously();
        using var scope = new AssertionScope();
        session!.AccessToken.Should().Be(SignedInClients.AccessToken);
        client.CurrentSession.Should().BeSameAs(session);
        this.server.VerifySingleReceivedRequest().WithPath("/signup");
    }

    [TestMethod]
    public async Task VerifyOTP_ShouldPostThePhoneTokenToVerifyAndAdoptTheSession_GivenASmsCode()
    {
        this.server.StubJson(Request.Create().WithPath("/verify").UsingPost(), SignedInClients.SessionJson);
        var client = TestClients.Against(this.server);
        var session = await client.VerifyOTP("+15555550123", "123456", MobileOtpType.SMS);
        using var scope = new AssertionScope();
        session!.AccessToken.Should().Be(SignedInClients.AccessToken);
        client.CurrentSession.Should().BeSameAs(session);
        this.server.VerifySingleReceivedRequest().WithPath("/verify").WithExactJsonBody("phone", "+15555550123").WithExactJsonBody("token", "123456").WithExactJsonBody("type", "sms");
    }

    [TestMethod]
    public async Task VerifyTokenHash_ShouldPostTheHashToVerifyAndAdoptTheSession_GivenAnEmailHash()
    {
        this.server.StubJson(Request.Create().WithPath("/verify").UsingPost(), SignedInClients.SessionJson);
        var client = TestClients.Against(this.server);
        var session = await client.VerifyTokenHash("the-hash");
        using var scope = new AssertionScope();
        session!.AccessToken.Should().Be(SignedInClients.AccessToken);
        client.CurrentSession.Should().BeSameAs(session);
        this.server.VerifySingleReceivedRequest().WithPath("/verify").WithExactJsonBody("token_hash", "the-hash").WithExactJsonBody("type", "email");
    }
}
