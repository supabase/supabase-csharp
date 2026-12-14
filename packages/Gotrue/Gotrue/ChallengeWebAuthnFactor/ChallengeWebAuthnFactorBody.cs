namespace Supabase.Gotrue.ChallengeWebAuthnFactor;

/// <summary>
/// The server parses the body of a WebAuthn challenge as JSON and refuses a request without one as <c>bad_json</c>,
/// so the request carries an empty object.
/// </summary>
internal sealed record ChallengeWebAuthnFactorBody
{
    internal static readonly ChallengeWebAuthnFactorBody Empty = new();
}
