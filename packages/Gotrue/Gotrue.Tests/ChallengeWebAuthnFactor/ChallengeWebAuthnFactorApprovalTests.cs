#region

using System;
using System.Threading.Tasks;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

#endregion

namespace Gotrue.Tests.ChallengeWebAuthnFactor;

/// <summary>
///     Pins the exact bytes the challenge of a WebAuthn MFA factor puts on the wire: an empty JSON object, since the
///     server parses the body of this request and rejects a missing one.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ChallengeWebAuthnFactorApprovalTests : RequestApprovalFixture
{
    private const string Challenge = """{"id":"64c24623-e24e-4c57-a75b-9107b0d4700d","type":"webauthn","expires_at":1793717400,"webauthn":{"type":"create","credential_options":{"publicKey":{"challenge":"j1XAvbnbXGbxrrCGzwm5WIvhRKkxM5KtGSDCcNUxFCg"}}}}""";
    private static readonly Guid FactorId = Guid.Parse("eb505b28-b3b5-4db1-b611-12e845eeaf43");

    [TestMethod]
    public async Task ChallengeWebAuthnFactorRequest_ShouldSendAnEmptyObject()
    {
        this.RespondTo($"/factors/{FactorId}/challenge", Challenge);
        await this.Api.ChallengeWebAuthnFactorAsync("user-jwt", FactorId);
        await this.Verify(this.EmittedRequestBody).UseDirectory("Data");
    }
}
