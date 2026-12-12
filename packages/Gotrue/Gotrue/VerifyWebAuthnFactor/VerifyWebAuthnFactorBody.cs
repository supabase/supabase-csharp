using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Supabase.Gotrue.ChallengeWebAuthnFactor;

namespace Supabase.Gotrue.VerifyWebAuthnFactor;

internal sealed record VerifyWebAuthnFactorBody
{
    private VerifyWebAuthnFactorBody(WebAuthnFactorChallenge challenge, JsonElement credential)
    {
        this.ChallengeId = challenge.Id;
        this.WebAuthn = new WebAuthnCredential(challenge.Type, credential);
    }

    [JsonPropertyName("challenge_id")]
    public Guid ChallengeId { get; }

    [JsonPropertyName("webauthn")]
    public WebAuthnCredential WebAuthn { get; }

    internal static VerifyWebAuthnFactorBody For(WebAuthnFactorChallenge challenge, JsonElement credential) =>
        credential.ValueKind == JsonValueKind.Object
            ? new VerifyWebAuthnFactorBody(challenge ?? throw new ArgumentNullException(nameof(challenge)), credential)
            : throw new ArgumentException("The WebAuthn credential must be a JSON object.", nameof(credential));

    internal sealed record WebAuthnCredential(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("credential_response")] JsonElement CredentialResponse);
}
