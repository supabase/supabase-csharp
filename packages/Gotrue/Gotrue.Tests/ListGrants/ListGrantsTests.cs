#region

using System;
using System.Threading.Tasks;
using FluentAssertions;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

#endregion

namespace Gotrue.Tests.ListGrants;

/// <summary>
///     End-to-end listing of the OAuth clients a user authorized, against the live stack. Each test registers its own OAuth
///     client and consents as its own new user.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class ListGrantsTests : OAuthServerFixture
{
    [TestMethod]
    public async Task ListGrantsAsync_ShouldReturnTheGrant_GivenUserConsentedToClient()
    {
        await this.SignUpNewUser();
        var clientId = await this.RegisterOAuthClient();
        await this.ApproveNewAuthorization(clientId, "state-grant");
        var grants = await this.Client.ListGrantsAsync();
        grants.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Client = new { Id = clientId, Uri = (Uri?) null },
            Scopes = new[] { "openid", "email", "profile" },
        }, "the grant carries the client and the scopes the user consented to");
    }

    [TestMethod]
    public async Task ListGrantsAsync_ShouldReturnNoGrants_GivenUserConsentedToNoClient()
    {
        await this.SignUpNewUser();
        var grants = await this.Client.ListGrantsAsync();
        grants.Should().BeEmpty("a new user authorized no client");
    }
}
