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
using Supabase.Gotrue.ListGrants;
using WireMock.RequestBuilders;
using static Supabase.Gotrue.Exceptions.FailureHint.Reason;

#endregion

namespace Gotrue.Tests.ListGrants;

/// <summary>
///     Pins how ListGrantsAsync lists the OAuth clients the signed-in user authorized: the GET request with the session
///     bearer, how the grants map, and the failures, against a stubbed server.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ListGrantsContractTests : OAuthServerContractFixture
{
    private const string Route = "/user/oauth/grants";

    [TestMethod]
    public async Task ListGrantsAsync_ShouldGetTheGrantsWithTheSessionBearer()
    {
        this.Answer(Request.Create().WithPath(Route).UsingGet(), HttpStatusCode.OK, "[]");
        await this.Client.ListGrantsAsync();
        this.Server.VerifySingleReceivedRequestTo(Route)
            .WithMethod(HttpMethod.Get)
            .WithoutQueryParam("client_id")
            .WithHeader("Authorization", BearerOfSignedInUser)
            .WithHeader("apikey", MockGotrueServer.ApiKey);
    }

    [TestMethod]
    public async Task ListGrantsAsync_ShouldReturnTheGrants()
    {
        this.Answer(Request.Create().WithPath(Route).UsingGet(), HttpStatusCode.OK, OAuthGrantResponses.Grants);
        (await this.Client.ListGrantsAsync()).Should().BeEquivalentTo(new[]
        {
            new OAuthGrant
            {
                Client = new OAuthAuthorizationClient
                {
                    Id = Guid.Parse("6ea7e0b6-ee41-4791-802c-ea0625ee8d6b"),
                    Name = "Example app",
                    Uri = new Uri("https://app.example"),
                    LogoUri = new Uri("https://app.example/logo.png"),
                },
                Scopes = new[] { "openid", "profile" },
                GrantedAt = new DateTimeOffset(2026, 11, 14, 12, 0, 0, TimeSpan.Zero),
            },
        }, "the auth server answers with one grant per authorized client");
    }

    [TestMethod]
    public async Task ListGrantsAsync_ShouldReturnNoGrants_GivenEmptyList()
    {
        this.Answer(Request.Create().WithPath(Route).UsingGet(), HttpStatusCode.OK, "[]");
        (await this.Client.ListGrantsAsync()).Should().BeEmpty("a user who authorized no client has no grants");
    }

    [TestMethod]
    public async Task ListGrantsAsync_ShouldThrowGotrueException_GivenNullResponseBody()
    {
        this.Answer(Request.Create().WithPath(Route).UsingGet(), HttpStatusCode.OK, "null");
        var listing = () => this.Client.ListGrantsAsync();
        await listing.Should().ThrowExactlyAsync<GotrueException>().WithMessage("*returned no OAuth grants*", "a 200 always carries the list; anything else is a broken response");
    }

    [TestMethod]
    public async Task ListGrantsAsync_ShouldThrowServerRejection_GivenDisabledOAuthServer()
    {
        this.Answer(Request.Create().WithPath(Route).UsingGet(), HttpStatusCode.NotFound, """{"code":404,"error_code":"feature_disabled","msg":"OAuth server is disabled"}""");
        var listing = () => this.Client.ListGrantsAsync();
        (await listing.Should().ThrowAsync<GotrueException>()).Which.ErrorCode.Should().Be("feature_disabled", "the auth server answers feature_disabled when its OAuth server is off");
    }

    [TestMethod]
    public async Task ListGrantsAsync_ShouldThrowNoSessionFound_GivenNoSession()
    {
        var listing = () => this.SignedOutClient.ListGrantsAsync();
        (await listing.Should().ThrowAsync<GotrueException>()).Which.Reason.Should().Be(NoSessionFound, "listing grants requires the signed-in user's access token");
    }

    [TestMethod]
    public async Task ListGrantsAsync_ShouldCancelTheRequest_GivenCancelledToken()
    {
        this.Answer(Request.Create().WithPath(Route).UsingGet(), HttpStatusCode.OK, "[]");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var listing = () => this.Client.ListGrantsAsync(cancellation.Token);
        await listing.Should().ThrowAsync<OperationCanceledException>("the cancellation token reaches the HTTP call");
    }
}
