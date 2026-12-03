#region

using System.Threading.Tasks;
using FluentAssertions;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

#endregion

namespace Gotrue.Tests.ApproveAuthorization;

/// <summary>
///     End-to-end approval of OAuth authorization requests against the live stack. Each test registers its own OAuth client
///     and authorization.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class ApproveAuthorizationTests : OAuthServerFixture
{
    [TestMethod]
    public async Task ApproveAuthorizationAsync_ShouldReturnCodeRedirect_GivenPendingAuthorization()
    {
        await this.SignUpNewUser();
        var authorizationId = await this.StartAuthorization(await this.RegisterOAuthClient(), "state-approve");
        await this.Client.GetAuthorizationDetailsAsync(authorizationId);
        var redirect = await this.Client.ApproveAuthorizationAsync(authorizationId);
        redirect.RedirectUrl.ToString().Should().StartWith(RedirectUri).And.Contain("code=").And.Contain("state=state-approve");
    }
}
