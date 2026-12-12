#region

using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue.ChallengeWebAuthnFactor;

#endregion

namespace Gotrue.Tests.VerifyWebAuthnFactor;

/// <summary>
///     Pins the exact bytes the verification of a WebAuthn MFA challenge puts on the wire: the challenge id, and the
///     ceremony type with the credential passed through verbatim under <c>webauthn</c>.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class VerifyWebAuthnFactorApprovalTests : RequestApprovalFixture
{
    private const string VerifiedSession = """{"access_token":"an-aal2-access-token","token_type":"bearer","expires_in":3600,"refresh_token":"an-aal2-refresh-token"}""";
    private const string FactorId = "eb505b28-b3b5-4db1-b611-12e845eeaf43";
    private static readonly Guid ChallengeId = Guid.Parse("64c24623-e24e-4c57-a75b-9107b0d4700d");

    [TestMethod]
    public async Task VerifyWebAuthnFactorRequest_ShouldSendTheChallengeIdTheTypeAndTheCredentialVerbatim()
    {
        this.RespondTo($"/factors/{FactorId}/verify", VerifiedSession);
        var credential = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VerifyWebAuthnFactor", "Data", "credential.json"))).RootElement;
        await this.Api.VerifyWebAuthnFactorAsync("user-jwt", FactorId, new WebAuthnFactorChallenge { Id = ChallengeId, Type = "create" }, credential);
        await this.Verify(this.EmittedRequestBody).UseDirectory("Data");
    }
}
