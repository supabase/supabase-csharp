#region

using System.Threading.Tasks;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

#endregion

namespace Gotrue.Tests.ApproveAuthorization;

/// <summary>Pins the exact bytes approving an OAuth authorization puts on the wire.</summary>
[TestClass]
[TestCategory("Contract")]
public class ApproveAuthorizationApprovalTests : RequestApprovalFixture
{
    [TestInitialize]
    public void AnswerWithRedirect() => this.RespondTo("/oauth/authorizations/authorization-id/consent", """{"redirect_url":"https://app.example/callback"}""");

    [TestMethod]
    public async Task ApproveAuthorizationRequest_ShouldSendTheAction()
    {
        await this.Api.ApproveAuthorizationAsync("an-access-token", "authorization-id");
        await this.Verify(this.EmittedRequestBody).UseDirectory("Data");
    }
}
