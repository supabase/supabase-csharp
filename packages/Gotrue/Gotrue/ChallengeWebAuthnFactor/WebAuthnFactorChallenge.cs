using System;
using System.Text.Json;

namespace Supabase.Gotrue.ChallengeWebAuthnFactor;

/// <summary>
/// A WebAuthn challenge issued by the auth server for an MFA factor. Hand <see cref="Options" /> to the platform's
/// WebAuthn API (for example <c>navigator.credentials.create()</c> or <c>navigator.credentials.get()</c> through
/// JavaScript interop, or Android's Credential Manager), then pass the credential it produces with <see cref="Id" />
/// and <see cref="Type" /> to <see cref="Interfaces.IGotrueClient{TUser,TSession}.VerifyWebAuthnFactorAsync" />.
/// </summary>
public sealed record WebAuthnFactorChallenge
{
    /// <summary>The id of the challenge, which the verification names. A challenge can be verified once.</summary>
    public Guid Id { get; init; }

    /// <summary>
    /// The ceremony the server asks for, as it sent it: <c>create</c> to register a credential for a factor that is not
    /// verified yet, <c>request</c> to prove possession of the credential of a verified factor.
    /// </summary>
    public string Type { get; init; } = null!;

    /// <summary>
    /// The WebAuthn options, in the W3C JSON format with binary fields as base64url strings, exactly as the server
    /// issued them. They are wrapped in a <c>publicKey</c> member, like the argument of
    /// <c>navigator.credentials.create()</c> and <c>navigator.credentials.get()</c>; a browser needs the binary fields
    /// decoded first, which <c>PublicKeyCredential.parseCreationOptionsFromJSON()</c> and
    /// <c>PublicKeyCredential.parseRequestOptionsFromJSON()</c> do for <c>publicKey</c>. The server names the credential
    /// after the user's email address, so for a user without one <c>publicKey.user.name</c> and
    /// <c>publicKey.user.displayName</c> are empty: set them before a <c>create</c> ceremony on a platform that needs
    /// a name.
    /// </summary>
    public JsonElement Options { get; init; }

    /// <summary>When the challenge stops being accepted.</summary>
    public DateTimeOffset ExpiresAt { get; init; }
}
