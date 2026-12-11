#region

using System;
using System.Threading.Tasks;
using FluentAssertions;
using Gotrue.Tests.Support;
using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;
using Supabase.Gotrue.Mfa;

#endregion

namespace Gotrue.Tests.Mfa;

/// <summary>
///     Base fixture for the MFA E2E tests: reuses the stateful client from <see cref="AuthClientFixture" /> and
///     adds a service-role admin client plus TOTP and WebAuthn enrollment helpers so each scenario reads as intent.
/// </summary>
public abstract class MfaFixture : AuthClientFixture
{
    private IGotrueAdminClient<User>? admin;
    protected IGotrueAdminClient<User> Admin => this.admin ??= TestClients.AdminAgainstCliStack();

    protected async Task<MfaEnrollResponse> EnrollTotp(string friendlyName = "Enroll test")
    {
        var enrollment = await this.Client.Enroll(new MfaEnrollParams { Issuer = "Supabase", FactorType = "totp", FriendlyName = friendlyName });
        enrollment.Should().NotBeNull();
        return enrollment!;
    }

    protected async Task<Guid> EnrollWebAuthn(string? friendlyName = null)
    {
        var enrollment = await this.Client.Enroll(new MfaEnrollParams { FactorType = "webauthn", FriendlyName = friendlyName });
        enrollment.Should().NotBeNull();
        return Guid.Parse(enrollment!.Id);
    }

    private protected async Task<SoftwarePasskey> VerifyWebAuthn(Guid factorId)
    {
        var challenge = await this.Client.ChallengeWebAuthnFactorAsync(factorId);
        var passkey = SoftwareAuthenticator.CreatePasskey(challenge.Options);
        await this.Client.VerifyWebAuthnFactorAsync(factorId, challenge.Id, challenge.Type, SoftwareAuthenticator.CreateCredential(passkey, challenge.Options));
        return passkey;
    }

    protected static string TotpCode(MfaEnrollResponse enrollment) =>
        TotpGenerator.GeneratePin(enrollment.Totp!.Secret, 30, 6);
}
