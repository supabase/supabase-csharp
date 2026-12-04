#region

using System.Threading.Tasks;
using FluentAssertions;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue.Exceptions;

#endregion

namespace Gotrue.Tests.RevokeGrant;

/// <summary>
///     End-to-end revocation of the authorization a user gave an OAuth client, against the live stack. Each test registers
///     its own OAuth client and consents as its own new user.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class RevokeGrantTests : OAuthServerFixture
{
    [TestMethod]
    public async Task RevokeGrantAsync_ShouldRemoveTheGrant_GivenUserConsentedToClient()
    {
        await this.SignUpNewUser();
        var clientId = await this.RegisterOAuthClient();
        await this.ApproveNewAuthorization(clientId, "state-revoke");
        await this.Client.RevokeGrantAsync(clientId);
        (await this.Client.ListGrantsAsync()).Should().BeEmpty("the user's only grant was revoked");
    }

    [TestMethod]
    public async Task RevokeGrantAsync_ShouldThrowServerRejection_GivenClientTheUserNeverAuthorized()
    {
        await this.SignUpNewUser();
        var clientId = await this.RegisterOAuthClient();
        var revoking = () => this.Client.RevokeGrantAsync(clientId);
        await revoking.Should().ThrowAsync<GotrueException>("the user has no grant for this client");
    }
}
