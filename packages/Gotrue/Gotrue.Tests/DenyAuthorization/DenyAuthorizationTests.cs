#region

using System.Threading.Tasks;
using FluentAssertions;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

#endregion

namespace Gotrue.Tests.DenyAuthorization;

/// <summary>
///     End-to-end denial of OAuth authorization requests against the live stack. Each test registers its own OAuth client
///     and authorization.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class DenyAuthorizationTests : OAuthServerFixture
{
    [TestMethod]
    public async Task DenyAuthorizationAsync_ShouldReturnAccessDeniedRedirect_GivenPendingAuthorization()
    {
        await this.SignUpNewUser();
        var authorizationId = await this.StartAuthorization(await this.RegisterOAuthClient(), "state-deny");
        await this.Client.GetAuthorizationDetailsAsync(authorizationId);
        var redirect = await this.Client.DenyAuthorizationAsync(authorizationId);
        redirect.RedirectUrl.ToString().Should().StartWith(RedirectUri).And.Contain("error=access_denied").And.Contain("state=state-deny");
    }
}
