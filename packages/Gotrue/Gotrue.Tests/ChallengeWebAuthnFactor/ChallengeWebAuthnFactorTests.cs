#region

using System;
using System.Threading.Tasks;
using FluentAssertions;
using Gotrue.Tests.Mfa;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue.Exceptions;

#endregion

namespace Gotrue.Tests.ChallengeWebAuthnFactor;

/// <summary>
///     End-to-end WebAuthn MFA challenges against the live stack, with WebAuthn MFA enabled in
///     <c>supabase/config.toml</c>. Each test signs up its own user and enrolls its own factor.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class ChallengeWebAuthnFactorTests : MfaFixture
{
    [TestMethod]
    public async Task ChallengeWebAuthnFactorAsync_ShouldAskToCreateACredential_GivenFactorNotVerifiedYet()
    {
        await this.SignUpNewUser();
        var factorId = await this.EnrollWebAuthn("Security key");
        var challenge = await this.Client.ChallengeWebAuthnFactorAsync(factorId);
        new { challenge.Type, RelyingParty = challenge.Options.GetProperty("publicKey").GetProperty("rp").GetProperty("id").GetString() }.Should().Be(
            new { Type = "create", RelyingParty = "localhost" },
            "an unverified factor has no credential yet, so the server issues creation options for its relying party (supabase/auth challengeWebAuthnFactor)");
    }

    [TestMethod]
    public async Task ChallengeWebAuthnFactorAsync_ShouldAskForAnAssertion_GivenVerifiedFactor()
    {
        await this.SignUpNewUser();
        var factorId = await this.EnrollWebAuthn();
        await this.VerifyWebAuthn(factorId);
        var challenge = await this.Client.ChallengeWebAuthnFactorAsync(factorId);
        new { challenge.Type, AllowedCredentials = challenge.Options.GetProperty("publicKey").GetProperty("allowCredentials").GetArrayLength() }.Should().Be(
            new { Type = "request", AllowedCredentials = 1 },
            "a verified factor is challenged for an assertion from the one credential it holds (supabase/auth challengeWebAuthnFactor)");
    }

    [TestMethod]
    public async Task ChallengeWebAuthnFactorAsync_ShouldThrowFactorNotFound_GivenFactorTheUserDoesNotHave()
    {
        await this.SignUpNewUser();
        var challenging = () => this.Client.ChallengeWebAuthnFactorAsync(Guid.NewGuid().ToString());
        (await challenging.Should().ThrowAsync<GotrueException>()).Which.ErrorCode.Should().Be("mfa_factor_not_found",
            "a factor is looked up among the signed-in user's own factors (supabase/auth loadFactor)");
    }
}
