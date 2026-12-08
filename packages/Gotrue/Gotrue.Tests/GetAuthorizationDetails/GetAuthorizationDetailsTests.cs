#region

using System;
using System.Threading.Tasks;
using FluentAssertions;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue.Exceptions;

#endregion

namespace Gotrue.Tests.GetAuthorizationDetails;

/// <summary>
///     End-to-end reading of OAuth authorization requests against the live stack: the details the user consents to, and the
///     redirect once the user already consented. Each test registers its own OAuth client and authorization.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class GetAuthorizationDetailsTests : OAuthServerFixture
{
    [TestMethod]
    public async Task GetAuthorizationDetailsAsync_ShouldReturnConsentDetails_GivenNewAuthorization()
    {
        var session = await this.SignUpNewUser();
        var clientId = await this.RegisterOAuthClient();
        var authorizationId = await this.StartAuthorization(clientId, "state-details");
        var authorization = await this.Client.GetAuthorizationDetailsAsync(authorizationId);
        authorization.Should().BeEquivalentTo(new
        {
            Details = new
            {
                AuthorizationId = authorizationId,
                RedirectUri = new Uri(RedirectUri),
                Client = new { Id = clientId },
                User = new { Id = Guid.Parse(session.User!.Id!), Email = session.User.Email },
                Scopes = new[] { "openid", "email", "profile" },
            },
            Redirect = (object?) null,
        }, "a user who never consented to the client is asked to");
    }

    [TestMethod]
    public async Task GetAuthorizationDetailsAsync_ShouldReturnRedirect_GivenConsentWasAlreadyGranted()
    {
        await this.SignUpNewUser();
        var clientId = await this.RegisterOAuthClient();
        await this.ApproveNewAuthorization(clientId, "state-first");
        var authorization = await this.Client.GetAuthorizationDetailsAsync(await this.StartAuthorization(clientId, "state-again"));
        authorization.Should().BeEquivalentTo(new { Details = (object?) null, Redirect = new { } }, "a user who already consented to the client is sent straight back");
        authorization.Redirect!.RedirectUrl.Query.Should().Contain("code=").And.Contain("state=state-again");
    }

    [TestMethod]
    public async Task GetAuthorizationDetailsAsync_ShouldThrowServerRejection_GivenUnknownAuthorization()
    {
        await this.SignUpNewUser();
        var reading = () => this.Client.GetAuthorizationDetailsAsync("unknown-authorization-id");
        (await reading.Should().ThrowAsync<GotrueException>()).Which.ErrorCode.Should().Be("oauth_authorization_not_found");
    }
}
