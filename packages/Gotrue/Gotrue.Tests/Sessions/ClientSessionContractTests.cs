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

#endregion

namespace Gotrue.Tests.Sessions;

/// <summary>
///     The session-bound operations of <c>Client</c> (update, reauthenticate, password reset, refresh, set session and
///     session-from-URL) send the request their endpoint expects with the session's access token.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ClientSessionContractTests
{
    private MockGotrueServer server = null!;

    [TestInitialize]
    public void TestInitialize() => this.server = new MockGotrueServer();

    [TestCleanup]
    public void TestCleanup() => this.server.Dispose();

    [TestMethod]
    public async Task Update_ShouldPutTheAttributesToUser_GivenASession()
    {
        var client = await SignedInClients.Create(this.server);
        this.server.StubJson(Request.Create().WithPath("/user").UsingPut(), SignedInClients.UserJson.Replace("signed-in@example.com", "updated@example.com"));
        var user = await client.Update(new UserAttributes { Email = "updated@example.com" });
        using var scope = new AssertionScope();
        user!.Email.Should().Be("updated@example.com");
        this.server.VerifySingleReceivedRequestTo("/user").WithMethod(HttpMethod.Put).WithExactJsonBody("email", "updated@example.com").WithHeader("Authorization", $"Bearer {SignedInClients.AccessToken}");
    }

    [TestMethod]
    public async Task Reauthenticate_ShouldGetReauthenticateAndReturnTrue_GivenASession()
    {
        var client = await SignedInClients.Create(this.server);
        this.server.StubJson(Request.Create().WithPath("/reauthenticate").UsingGet(), "{}");
        var sent = await client.Reauthenticate();
        using var scope = new AssertionScope();
        sent.Should().BeTrue();
        this.server.VerifySingleReceivedRequestTo("/reauthenticate").WithHeader("Authorization", $"Bearer {SignedInClients.AccessToken}");
    }

    [TestMethod]
    public async Task ResetPasswordForEmail_ShouldPostTheEmailToRecover_GivenAnEmail()
    {
        this.server.StubJson(Request.Create().WithPath("/recover").UsingPost(), "{}");
        (await TestClients.Against(this.server).ResetPasswordForEmail("reset@example.com")).Should().BeTrue();
        this.server.VerifySingleReceivedRequest().WithPath("/recover").WithExactJsonBody("email", "reset@example.com");
    }

    [TestMethod]
    public async Task RefreshSession_ShouldRefreshTheTokenAndReloadTheUser_GivenASession()
    {
        var client = await SignedInClients.Create(this.server);
        this.server.StubJson(Request.Create().WithPath("/token").WithParam("grant_type", "refresh_token").UsingPost(), SignedInClients.SessionJson.Replace("signed-in-access-token", "refreshed-access-token"));
        this.server.StubJson(Request.Create().WithPath("/user").UsingGet(), SignedInClients.UserJson.Replace("signed-in@example.com", "reloaded@example.com"));
        var session = await client.RefreshSession();
        using var scope = new AssertionScope();
        session!.User!.Email.Should().Be("reloaded@example.com");
        this.server.VerifyLastReceivedRequestTo("/token").WithExactJsonBody("refresh_token", SignedInClients.RefreshToken);
        this.server.VerifySingleReceivedRequestTo("/user").WithHeader("Authorization", "Bearer refreshed-access-token");
    }

    [TestMethod]
    public async Task SetSession_ShouldRefreshTheTokens_GivenForcedRefresh()
    {
        this.server.StubJson(Request.Create().WithPath("/token").WithParam("grant_type", "refresh_token").UsingPost(), SignedInClients.SessionJson);
        var session = await TestClients.Against(this.server).SetSession(AccessTokens.Valid(), "old-refresh-token", true);
        using var scope = new AssertionScope();
        session.AccessToken.Should().Be(SignedInClients.AccessToken);
        this.server.VerifySingleReceivedRequest().WithPath("/token").WithExactJsonBody("refresh_token", "old-refresh-token");
    }

    [TestMethod]
    public async Task SetSession_ShouldLoadTheUserWithTheGivenToken_GivenAValidAccessToken()
    {
        this.server.StubJson(Request.Create().WithPath("/user").UsingGet(), SignedInClients.UserJson);
        var accessToken = AccessTokens.Valid();
        var session = await TestClients.Against(this.server).SetSession(accessToken, "given-refresh-token");
        using var scope = new AssertionScope();
        session.User!.Id.Should().Be(SignedInClients.UserId);
        this.server.VerifySingleReceivedRequest().WithPath("/user").WithHeader("Authorization", $"Bearer {accessToken}");
    }

    [TestMethod]
    public async Task GetSessionFromUrl_ShouldLoadTheUserAndReturnTheSession_GivenACallbackUrl()
    {
        this.server.StubJson(Request.Create().WithPath("/user").UsingGet(), SignedInClients.UserJson);
        var uri = new Uri("https://app.example.com/callback#access_token=callback-access-token&expires_in=3600&refresh_token=callback-refresh-token&token_type=bearer");
        var session = await TestClients.Against(this.server).GetSessionFromUrl(uri, false);
        using var scope = new AssertionScope();
        session!.User!.Id.Should().Be(SignedInClients.UserId);
        session.RefreshToken.Should().Be("callback-refresh-token");
        this.server.VerifySingleReceivedRequest().WithPath("/user").WithHeader("Authorization", "Bearer callback-access-token");
    }
}
