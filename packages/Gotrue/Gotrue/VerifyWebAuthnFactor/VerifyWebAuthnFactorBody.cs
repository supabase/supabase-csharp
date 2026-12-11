using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Supabase.Gotrue.VerifyWebAuthnFactor;

internal sealed record VerifyWebAuthnFactorBody
{
    private VerifyWebAuthnFactorBody(Guid challengeId, WebAuthnCredential webAuthn)
    {
        this.ChallengeId = challengeId;
        this.WebAuthn = webAuthn;
    }

    [JsonPropertyName("challenge_id")]
    public Guid ChallengeId { get; }

    [JsonPropertyName("webauthn")]
    public WebAuthnCredential WebAuthn { get; }

    internal static VerifyWebAuthnFactorBody For(Guid challengeId, string type, JsonElement credential) =>
        credential.ValueKind == JsonValueKind.Object
            ? new VerifyWebAuthnFactorBody(challengeId, new WebAuthnCredential(type, credential))
            : throw new ArgumentException("The WebAuthn credential must be a JSON object.", nameof(credential));

    internal sealed record WebAuthnCredential(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("credential_response")] JsonElement CredentialResponse);
}
