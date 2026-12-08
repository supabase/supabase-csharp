#region

using System;
using System.Net.Http;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using WireMock.RequestBuilders;
using static Supabase.Gotrue.Constants;
using static Supabase.Gotrue.StatelessClient;

#endregion

namespace Gotrue.Tests.Stateless;

/// <summary>
///     The stateless client's sign-in, verification, update and session operations send the request their endpoint
///     expects and return what the server answered without storing a session.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class StatelessAuthenticationContractTests
{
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
    public async Task Settings_ShouldGetSettings_GivenOptions()
    {
        this.server.StubJson(Request.Create().WithPath("/settings").UsingGet(), """{ "disable_signup": true }""");
        var settings = await this.client.SettingsAsync(this.options);
        using var scope = new AssertionScope();
        settings!.DisableSignup.Should().BeTrue();
        this.server.VerifySingleReceivedRequest().WithPath("/settings");
    }

    [TestMethod]
    public async Task SignIn_ShouldPostTheEmailToMagicLink_GivenAnEmail()
    {
        this.server.StubJson(Request.Create().WithPath("/magiclink").UsingPost(), "{}");
        (await this.client.SignIn("magic@example.com", this.options)).Should().BeTrue();
        this.server.VerifySingleReceivedRequest().WithPath("/magiclink").WithExactJsonBody("email", "magic@example.com");
    }

    [TestMethod]
    public async Task SignIn_ShouldPostThePhoneToOtpWithoutSession_GivenPhoneAndNoPassword()
    {
        this.server.StubJson(Request.Create().WithPath("/otp").UsingPost(), "{}");
        var session = await this.client.SignIn(SignInType.Phone, "+15555550123", null, this.options);
        using var scope = new AssertionScope();
        session.Should().BeNull();
        this.server.VerifySingleReceivedRequest().WithPath("/otp").WithExactJsonBody("phone", "+15555550123");
    }

    [TestMethod]
    public async Task VerifyOTP_ShouldPostThePhoneTokenToVerify_GivenASmsCode()
    {
        this.server.StubJson(Request.Create().WithPath("/verify").UsingPost(), SignedInClients.SessionJson);
        var session = await this.client.VerifyOTP("+15555550123", "123456", this.options, MobileOtpType.SMS);
        using var scope = new AssertionScope();
        session!.AccessToken.Should().Be(SignedInClients.AccessToken);
        this.server.VerifySingleReceivedRequest().WithPath("/verify").WithExactJsonBody("phone", "+15555550123").WithExactJsonBody("token", "123456").WithExactJsonBody("type", "sms");
    }

    [TestMethod]
    public async Task VerifyOTP_ShouldPostTheEmailTokenToVerify_GivenAnEmailCode()
    {
        this.server.StubJson(Request.Create().WithPath("/verify").UsingPost(), SignedInClients.SessionJson);
        var session = await this.client.VerifyOTP("otp@example.com", "654321", this.options, EmailOtpType.MagicLink);
        using var scope = new AssertionScope();
        session!.AccessToken.Should().Be(SignedInClients.AccessToken);
        this.server.VerifySingleReceivedRequest().WithPath("/verify").WithExactJsonBody("email", "otp@example.com").WithExactJsonBody("type", "magiclink");
    }

    [TestMethod]
    public async Task VerifyTokenHash_ShouldPostTheHashToVerify_GivenAnEmailHash()
    {
        this.server.StubJson(Request.Create().WithPath("/verify").UsingPost(), SignedInClients.SessionJson);
        var session = await this.client.VerifyTokenHash("the-hash", this.options);
        using var scope = new AssertionScope();
        session!.AccessToken.Should().Be(SignedInClients.AccessToken);
        this.server.VerifySingleReceivedRequest().WithPath("/verify").WithExactJsonBody("token_hash", "the-hash").WithExactJsonBody("type", "email");
    }

    [TestMethod]
    public async Task Update_ShouldPutTheAttributesToUserWithTheAccessToken_GivenAttributes()
    {
        this.server.StubJson(Request.Create().WithPath("/user").UsingPut(), SignedInClients.UserJson);
        var user = await this.client.Update("user-access-token", new UserAttributes { Email = "updated@example.com" }, this.options);
        using var scope = new AssertionScope();
        user!.Id.Should().Be(SignedInClients.UserId);
        this.server.VerifySingleReceivedRequest().WithPath("/user").WithMethod(HttpMethod.Put).WithExactJsonBody("email", "updated@example.com").WithHeader("Authorization", "Bearer user-access-token");
    }

    [TestMethod]
    public async Task ResetPasswordForEmail_ShouldPostTheEmailToRecover_GivenAnEmail()
    {
        this.server.StubJson(Request.Create().WithPath("/recover").UsingPost(), "{}");
        (await this.client.ResetPasswordForEmail("reset@example.com", this.options)).Should().BeTrue();
        this.server.VerifySingleReceivedRequest().WithPath("/recover").WithExactJsonBody("email", "reset@example.com");
    }

    [TestMethod]
    public async Task ExchangeCodeForSession_ShouldPostTheCodeAndVerifierToPkceToken_GivenACode()
    {
        this.server.StubJson(Request.Create().WithPath("/token").UsingPost(), SignedInClients.SessionJson);
        var session = await this.client.ExchangeCodeForSession("the-verifier", "the-code", this.options);
        using var scope = new AssertionScope();
        session!.AccessToken.Should().Be(SignedInClients.AccessToken);
        this.server.VerifySingleReceivedRequest().WithQueryParam("grant_type", "pkce").WithExactJsonBody("auth_code", "the-code").WithExactJsonBody("code_verifier", "the-verifier");
    }

    [TestMethod]
    public async Task GetSessionFromUrl_ShouldLoadTheUserWithTheCallbackToken_GivenACallbackUrl()
    {
        this.server.StubJson(Request.Create().WithPath("/user").UsingGet(), SignedInClients.UserJson);
        var uri = new Uri("https://app.example.com/callback?access_token=callback-access-token&expires_in=3600&refresh_token=callback-refresh-token&token_type=bearer");
        var session = await this.client.GetSessionFromUrl(uri, this.options);
        using var scope = new AssertionScope();
        session!.User!.Id.Should().Be(SignedInClients.UserId);
        this.server.VerifySingleReceivedRequest().WithPath("/user").WithHeader("Authorization", "Bearer callback-access-token");
    }

    [TestMethod]
    public async Task RefreshToken_ShouldPostTheRefreshTokenWithTheAccessToken_GivenBothTokens()
    {
        this.server.StubJson(Request.Create().WithPath("/token").UsingPost(), SignedInClients.SessionJson);
        var session = await this.client.RefreshToken("old-access-token", "old-refresh-token", this.options);
        using var scope = new AssertionScope();
        session!.AccessToken.Should().Be(SignedInClients.AccessToken);
        this.server.VerifySingleReceivedRequest().WithQueryParam("grant_type", "refresh_token").WithExactJsonBody("refresh_token", "old-refresh-token").WithHeader("Authorization", "Bearer old-access-token");
    }

    [TestMethod]
    public async Task RefreshToken_ShouldPostTheRefreshToken_GivenOnlyTheRefreshToken()
    {
        this.server.StubJson(Request.Create().WithPath("/token").UsingPost(), SignedInClients.SessionJson);
        var session = await this.client.RefreshToken("old-refresh-token", this.options);
        using var scope = new AssertionScope();
        session!.AccessToken.Should().Be(SignedInClients.AccessToken);
        this.server.VerifySingleReceivedRequest().WithQueryParam("grant_type", "refresh_token").WithExactJsonBody("refresh_token", "old-refresh-token");
    }
}
