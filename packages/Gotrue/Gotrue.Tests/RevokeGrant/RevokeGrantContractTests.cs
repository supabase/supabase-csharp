#region

using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue.Exceptions;
using WireMock.RequestBuilders;
using static Supabase.Gotrue.Exceptions.FailureHint.Reason;

#endregion

namespace Gotrue.Tests.RevokeGrant;

/// <summary>
///     Pins how RevokeGrantAsync revokes the authorization the signed-in user gave an OAuth client: the DELETE request with
///     the client id and the session bearer, and the failures, against a stubbed server.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class RevokeGrantContractTests : OAuthServerContractFixture
{
    private const string Route = "/user/oauth/grants";
    private static readonly Guid ClientId = Guid.Parse("6ea7e0b6-ee41-4791-802c-ea0625ee8d6b");

    [TestMethod]
    public async Task RevokeGrantAsync_ShouldDeleteTheGrantOfTheClientWithTheSessionBearer()
    {
        this.Answer(Request.Create().WithPath(Route).UsingDelete(), HttpStatusCode.NoContent, string.Empty);
        await this.Client.RevokeGrantAsync(ClientId);
        this.Server.VerifySingleReceivedRequestTo(Route)
            .WithMethod(HttpMethod.Delete)
            .WithQueryParam("client_id", ClientId.ToString())
            .WithHeader("Authorization", BearerOfSignedInUser)
            .WithHeader("apikey", MockGotrueServer.ApiKey);
    }

    [TestMethod]
    public async Task RevokeGrantAsync_ShouldThrowServerRejection_GivenUnknownGrant()
    {
        this.Answer(Request.Create().WithPath(Route).UsingDelete(), HttpStatusCode.NotFound, """{"code":404,"error_code":"oauth_consent_not_found","msg":"Grant not found"}""");
        var revoking = () => this.Client.RevokeGrantAsync(ClientId);
        (await revoking.Should().ThrowAsync<GotrueException>()).Which.ErrorCode.Should().Be("oauth_consent_not_found", "the auth server answers 404 for a client the user never authorized");
    }

    [TestMethod]
    public async Task RevokeGrantAsync_ShouldThrowNoSessionFound_GivenNoSession()
    {
        var revoking = () => this.SignedOutClient.RevokeGrantAsync(ClientId);
        (await revoking.Should().ThrowAsync<GotrueException>()).Which.Reason.Should().Be(NoSessionFound, "revoking a grant requires the signed-in user's access token");
    }

    [TestMethod]
    public async Task RevokeGrantAsync_ShouldCancelTheRequest_GivenCancelledToken()
    {
        this.Answer(Request.Create().WithPath(Route).UsingDelete(), HttpStatusCode.NoContent, string.Empty);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var revoking = () => this.Client.RevokeGrantAsync(ClientId, cancellation.Token);
        await revoking.Should().ThrowAsync<OperationCanceledException>("the cancellation token reaches the HTTP call");
    }
}
