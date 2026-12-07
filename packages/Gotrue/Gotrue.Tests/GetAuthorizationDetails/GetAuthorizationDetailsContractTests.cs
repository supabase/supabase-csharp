#region

using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue.Common;
using Supabase.Gotrue.Exceptions;
using Supabase.Gotrue.GetAuthorizationDetails;
using WireMock.RequestBuilders;
using static Supabase.Gotrue.Exceptions.FailureHint.Reason;

#endregion

namespace Gotrue.Tests.GetAuthorizationDetails;

/// <summary>
///     Pins how GetAuthorizationDetailsAsync reads an OAuth authorization request: the GET request with the escaped id and
///     the session bearer, how the details and the redirect answers map, and the failures, against a stubbed server.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class GetAuthorizationDetailsContractTests : OAuthServerContractFixture
{
    private const string Route = "/oauth/authorizations/authorization-id";

    [TestMethod]
    public async Task GetAuthorizationDetailsAsync_ShouldGetTheAuthorizationWithTheSessionBearer()
    {
        this.Answer(Request.Create().WithPath(Route).UsingGet(), HttpStatusCode.OK, OAuthAuthorizationResponses.Details);
        await this.Client.GetAuthorizationDetailsAsync("authorization-id");
        this.Server.VerifySingleReceivedRequestTo(Route)
            .WithMethod(HttpMethod.Get)
            .WithHeader("Authorization", BearerOfSignedInUser)
            .WithHeader("apikey", MockGotrueServer.ApiKey);
    }

    [TestMethod]
    public async Task GetAuthorizationDetailsAsync_ShouldReturnDetails_GivenConsentIsRequired()
    {
        this.Answer(Request.Create().WithPath(Route).UsingGet(), HttpStatusCode.OK, OAuthAuthorizationResponses.Details);
        (await this.Client.GetAuthorizationDetailsAsync("authorization-id")).Should().BeEquivalentTo(new OAuthAuthorizationResponse
        {
            Details = new OAuthAuthorizationDetails
            {
                AuthorizationId = "authorization-id",
                RedirectUri = new Uri("https://app.example/callback"),
                Client = new OAuthAuthorizationClient
                {
                    Id = Guid.Parse("6ea7e0b6-ee41-4791-802c-ea0625ee8d6b"),
                    Name = "Example app",
                    Uri = new Uri("https://app.example"),
                    LogoUri = new Uri("https://app.example/logo.png"),
                },
                User = new OAuthAuthorizationUser { Id = Guid.Parse("0b8f5d4c-3b8e-4f1a-9a52-2f3c1d7e6a90"), Email = "user@example.com" },
                Scopes = ["openid", "profile", "email"],
            },
        }, "the auth server answers with the details when the user has to consent");
    }

    [TestMethod]
    public async Task GetAuthorizationDetailsAsync_ShouldReturnRedirect_GivenConsentWasAlreadyGranted()
    {
        this.Answer(Request.Create().WithPath(Route).UsingGet(), HttpStatusCode.OK, OAuthAuthorizationResponses.Redirect);
        (await this.Client.GetAuthorizationDetailsAsync("authorization-id")).Should().BeEquivalentTo(new OAuthAuthorizationResponse
        {
            Redirect = new OAuthRedirect { RedirectUrl = new Uri("https://app.example/callback?code=auth-code&state=state") },
        }, "the auth server answers with the redirect when the user already consented to this client");
    }

    [TestMethod]
    public async Task GetAuthorizationDetailsAsync_ShouldEscapeTheAuthorizationId_GivenReservedCharacters()
    {
        this.Answer(Request.Create().WithPath("/oauth/authorizations/*").UsingGet(), HttpStatusCode.OK, OAuthAuthorizationResponses.Details);
        await this.Client.GetAuthorizationDetailsAsync("a/b?c");
        this.Server.VerifySingleReceivedRequestTo("/oauth/authorizations/a/b?c").WithEncodedPath("/oauth/authorizations/a%2Fb%3Fc");
    }

    [TestMethod]
    [DataRow(".")]
    [DataRow("..")]
    public async Task GetAuthorizationDetailsAsync_ShouldThrowArgumentException_GivenDotSegment(string authorizationId)
    {
        var reading = () => this.Client.GetAuthorizationDetailsAsync(authorizationId);
        await reading.Should().ThrowAsync<ArgumentException>("System.Uri resolves a dot segment into another route");
    }

    [TestMethod]
    public async Task GetAuthorizationDetailsAsync_ShouldThrowGotrueException_GivenNullResponseBody()
    {
        this.Answer(Request.Create().WithPath(Route).UsingGet(), HttpStatusCode.OK, "null");
        var reading = () => this.Client.GetAuthorizationDetailsAsync("authorization-id");
        await reading.Should().ThrowExactlyAsync<GotrueException>().WithMessage("*returned no OAuth authorization*",
            "a 200 always carries the authorization; anything else is a broken response");
    }

    [TestMethod]
    public async Task GetAuthorizationDetailsAsync_ShouldThrowServerRejection_GivenUnknownAuthorization()
    {
        this.Answer(Request.Create().WithPath(Route).UsingGet(), HttpStatusCode.NotFound, """{"code":404,"error_code":"oauth_authorization_not_found","msg":"Authorization not found"}""");
        var reading = () => this.Client.GetAuthorizationDetailsAsync("authorization-id");
        (await reading.Should().ThrowAsync<GotrueException>()).Which.ErrorCode.Should().Be("oauth_authorization_not_found",
            "the auth server answers 404 for an authorization it does not know");
    }

    [TestMethod]
    public async Task GetAuthorizationDetailsAsync_ShouldThrowNoSessionFound_GivenNoSession()
    {
        var reading = () => this.SignedOutClient.GetAuthorizationDetailsAsync("authorization-id");
        (await reading.Should().ThrowAsync<GotrueException>()).Which.Reason.Should().Be(NoSessionFound, "reading an authorization requires the signed-in user's access token");
    }

    [TestMethod]
    public async Task GetAuthorizationDetailsAsync_ShouldCancelTheRequest_GivenCancelledToken()
    {
        this.Answer(Request.Create().WithPath(Route).UsingGet(), HttpStatusCode.OK, OAuthAuthorizationResponses.Details);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var reading = () => this.Client.GetAuthorizationDetailsAsync("authorization-id", cancellation.Token);
        await reading.Should().ThrowAsync<OperationCanceledException>("the cancellation token reaches the HTTP call");
    }
}
