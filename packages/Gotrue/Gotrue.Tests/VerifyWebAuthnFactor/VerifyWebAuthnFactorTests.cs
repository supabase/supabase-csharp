#region

using System.Threading.Tasks;
using FluentAssertions;
using Gotrue.Tests.Mfa;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue.Exceptions;
using Supabase.Gotrue.Mfa;
using static Gotrue.Tests.TestUtils;

#endregion

namespace Gotrue.Tests.VerifyWebAuthnFactor;

/// <summary>
///     End-to-end WebAuthn MFA verifications against the live stack, with WebAuthn MFA enabled in
///     <c>supabase/config.toml</c>. Each test signs up its own user and enrolls its own factor;
///     <see cref="SoftwareAuthenticator" /> answers the options the SDK fetched, as a platform authenticator would.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class VerifyWebAuthnFactorTests : MfaFixture
{
    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldRaiseTheSessionToAal2_GivenCredentialCreatedForTheChallenge()
    {
        await this.SignUpNewUser();
        var factorId = await this.EnrollWebAuthn("Security key");
        await this.VerifyWebAuthn(factorId);
        (await this.Client.GetAuthenticatorAssuranceLevel())!.CurrentLevel.Should().Be(AuthenticatorAssuranceLevel.aal2,
            "a verified create ceremony answers with an aal2 session, which replaces the current one (supabase/auth verifyWebAuthnFactor)");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldListTheFactorAsVerified_GivenCredentialCreatedForTheChallenge()
    {
        await this.SignUpNewUser();
        var factorId = await this.EnrollWebAuthn();
        await this.VerifyWebAuthn(factorId);
        (await this.Client.ListFactors())!.WebAuthn.Should().ContainSingle("a create ceremony verifies the factor it answers")
            .Which.Id.Should().Be(factorId.ToString(), "the session the verification answers with carries the user's factors");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldRaiseANewSignInToAal2_GivenAssertionFromTheFactorsCredential()
    {
        await this.SignUpNewUser();
        var factorId = await this.EnrollWebAuthn();
        var passkey = await this.VerifyWebAuthn(factorId);
        await this.Client.SignIn(this.Client.CurrentUser!.Email!, Password);
        var challenge = await this.Client.ChallengeWebAuthnFactorAsync(factorId);
        await this.Client.VerifyWebAuthnFactorAsync(factorId, challenge.Id, challenge.Type, SoftwareAuthenticator.SignAssertion(passkey, challenge.Options));
        (await this.Client.GetAuthenticatorAssuranceLevel())!.CurrentLevel.Should().Be(AuthenticatorAssuranceLevel.aal2,
            "a password sign-in is aal1 until the factor's credential signs the request challenge (supabase/auth verifyWebAuthnFactor)");
    }

    [TestMethod]
    public async Task VerifyWebAuthnFactorAsync_ShouldThrowValidationFailed_GivenCredentialOfTheOtherCeremony()
    {
        await this.SignUpNewUser();
        var factorId = await this.EnrollWebAuthn();
        var challenge = await this.Client.ChallengeWebAuthnFactorAsync(factorId);
        var verifying = () => this.Client.VerifyWebAuthnFactorAsync(factorId, challenge.Id, "request", SoftwareAuthenticator.CreateCredential(challenge.Options));
        (await verifying.Should().ThrowAsync<GotrueException>()).Which.ErrorCode.Should().Be("validation_failed",
            "the server parses the credential as the ceremony the type names, and a registration is not an assertion (supabase/auth verifyWebAuthnFactor)");
    }
}
