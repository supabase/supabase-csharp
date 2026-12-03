#region

using System.Threading.Tasks;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

#endregion

namespace Gotrue.Tests.DenyAuthorization;

/// <summary>Pins the exact bytes denying an OAuth authorization puts on the wire.</summary>
[TestClass]
[TestCategory("Contract")]
public class DenyAuthorizationApprovalTests : RequestApprovalFixture
{
    [TestInitialize]
    public void AnswerWithRedirect() => this.RespondTo("/oauth/authorizations/authorization-id/consent", """{"redirect_url":"https://app.example/callback"}""");

    [TestMethod]
    public async Task DenyAuthorizationRequest_ShouldSendTheAction()
    {
        await this.Api.DenyAuthorizationAsync("an-access-token", "authorization-id");
        await this.Verify(this.EmittedRequestBody).UseDirectory("Data");
    }
}
