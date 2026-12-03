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
using WireMock.RequestBuilders;
using static Supabase.Gotrue.Exceptions.FailureHint.Reason;

#endregion

namespace Gotrue.Tests.ApproveAuthorization;

/// <summary>
///     Pins how ApproveAuthorizationAsync approves an OAuth authorization request: the POST request with the escaped id, the
///     action and the session bearer, how the redirect maps, and the failures, against a stubbed server.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ApproveAuthorizationContractTests : OAuthServerContractFixture
{
    private const string Route = "/oauth/authorizations/authorization-id/consent";
    private const string Redirect = """{"redirect_url":"https://app.example/callback?code=auth-code&state=state"}""";

    [TestMethod]
    public async Task ApproveAuthorizationAsync_ShouldPostTheActionWithTheSessionBearer()
    {
        this.Answer(Request.Create().WithPath(Route).UsingPost(), HttpStatusCode.OK, Redirect);
        await this.Client.ApproveAuthorizationAsync("authorization-id");
        this.Server.VerifySingleReceivedRequestTo(Route)
            .WithMethod(HttpMethod.Post)
            .WithHeader("Authorization", BearerOfSignedInUser)
            .WithHeader("apikey", MockGotrueServer.ApiKey)
            .WithJsonContentType()
            .WithExactJsonBody("action", "approve");
    }

    [TestMethod]
    public async Task ApproveAuthorizationAsync_ShouldReturnTheRedirect()
    {
        this.Answer(Request.Create().WithPath(Route).UsingPost(), HttpStatusCode.OK, Redirect);
        (await this.Client.ApproveAuthorizationAsync("authorization-id")).Should().Be(new OAuthRedirect { RedirectUrl = new Uri("https://app.example/callback?code=auth-code&state=state") },
            "the auth server answers with where to send the user back to the OAuth client");
    }

    [TestMethod]
    public async Task ApproveAuthorizationAsync_ShouldEscapeTheAuthorizationId_GivenReservedCharacters()
    {
        this.Answer(Request.Create().WithPath("/oauth/authorizations/*/consent").UsingPost(), HttpStatusCode.OK, Redirect);
        await this.Client.ApproveAuthorizationAsync("a/b?c");
        this.Server.VerifySingleReceivedRequestTo("/oauth/authorizations/a/b?c/consent").WithEncodedPath("/oauth/authorizations/a%2Fb%3Fc/consent");
    }

    [TestMethod]
    public async Task ApproveAuthorizationAsync_ShouldThrowGotrueException_GivenNullResponseBody()
    {
        this.Answer(Request.Create().WithPath(Route).UsingPost(), HttpStatusCode.OK, "null");
        var deciding = () => this.Client.ApproveAuthorizationAsync("authorization-id");
        await deciding.Should().ThrowExactlyAsync<GotrueException>().WithMessage("*returned no OAuth redirect*", "a 200 always carries the redirect; anything else is a broken response");
    }

    [TestMethod]
    public async Task ApproveAuthorizationAsync_ShouldThrowServerRejection_GivenUnknownAuthorization()
    {
        this.Answer(Request.Create().WithPath(Route).UsingPost(), HttpStatusCode.NotFound, """{"code":404,"error_code":"oauth_authorization_not_found","msg":"Authorization not found"}""");
        var deciding = () => this.Client.ApproveAuthorizationAsync("authorization-id");
        (await deciding.Should().ThrowAsync<GotrueException>()).Which.ErrorCode.Should().Be("oauth_authorization_not_found", "the auth server answers 404 for an authorization it does not know");
    }

    [TestMethod]
    public async Task ApproveAuthorizationAsync_ShouldThrowNoSessionFound_GivenNoSession()
    {
        var deciding = () => this.SignedOutClient.ApproveAuthorizationAsync("authorization-id");
        (await deciding.Should().ThrowAsync<GotrueException>()).Which.Reason.Should().Be(NoSessionFound, "deciding an authorization requires the signed-in user's access token");
    }

    [TestMethod]
    public async Task ApproveAuthorizationAsync_ShouldCancelTheRequest_GivenCancelledToken()
    {
        this.Answer(Request.Create().WithPath(Route).UsingPost(), HttpStatusCode.OK, Redirect);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var deciding = () => this.Client.ApproveAuthorizationAsync("authorization-id", cancellation.Token);
        await deciding.Should().ThrowAsync<OperationCanceledException>("the cancellation token reaches the HTTP call");
    }

    [TestMethod]
    public async Task ApproveAuthorizationAsync_ShouldThrowServerRejection_GivenAuthorizationAlreadyDecided()
    {
        this.Answer(Request.Create().WithPath(Route).UsingPost(), HttpStatusCode.BadRequest, """{"code":400,"error_code":"validation_failed","msg":"authorization request is no longer pending"}""");
        var deciding = () => this.Client.ApproveAuthorizationAsync("authorization-id");
        (await deciding.Should().ThrowAsync<GotrueException>()).Which.ErrorCode.Should().Be("validation_failed", "the auth server answers 400 once an authorization was approved or denied");
    }
}
