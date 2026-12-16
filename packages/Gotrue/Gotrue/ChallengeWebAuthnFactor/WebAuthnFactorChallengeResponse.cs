using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Supabase.Gotrue.Common;
using Supabase.Gotrue.Exceptions;

namespace Supabase.Gotrue.ChallengeWebAuthnFactor;

internal sealed record WebAuthnFactorChallengeResponse
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("expires_at")]
    public long ExpiresAt { get; init; }

    [JsonPropertyName("webauthn")]
    public WebAuthnCeremony? WebAuthn { get; init; }

    internal static WebAuthnFactorChallenge Read(WebAuthnFactorChallengeResponse? response) =>
        response?.ToChallenge() ?? throw new GotrueException("The auth server returned no WebAuthn challenge.");

    private WebAuthnFactorChallenge? ToChallenge() =>
        this.WebAuthn is { Type: not null, CredentialOptions.ValueKind: JsonValueKind.Object } ceremony
            ? new WebAuthnFactorChallenge
            {
                Id = this.Id,
                Type = ceremony.Type,
                Options = ceremony.CredentialOptions,
                ExpiresAt = DateTimeOffset.FromUnixTimeSeconds(this.ExpiresAt),
            }
            : null;

    internal sealed record WebAuthnCeremony
    {
        [JsonPropertyName("type")]
        public string Type { get; init; } = null!;

        [JsonPropertyName("credential_options")]
        public JsonElement CredentialOptions { get; init; }
    }
}
