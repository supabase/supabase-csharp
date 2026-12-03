using System.Text.Json.Serialization;
using Supabase.Gotrue.Common;
using Supabase.Gotrue.Exceptions;

namespace Supabase.Gotrue.GetAuthorizationDetails;

/// <summary>
/// The answer to an OAuth authorization request: the details to ask the user about, or, when the user already
/// consented, the redirect to follow. Exactly one of <see cref="Details" /> and <see cref="Redirect" /> is set.
/// </summary>
[JsonConverter(typeof(OAuthAuthorizationResponseConverter))]
public sealed record OAuthAuthorizationResponse
{
    /// <summary>What to ask the user to consent to. Null when <see cref="Redirect" /> is set.</summary>
    public OAuthAuthorizationDetails? Details { get; init; }

    /// <summary>Where to send the user when consent was already granted. Null when <see cref="Details" /> is set.</summary>
    public OAuthRedirect? Redirect { get; init; }

    internal static OAuthAuthorizationResponse Require(OAuthAuthorizationResponse? response) =>
        response ?? throw new GotrueException("The auth server returned no OAuth authorization.");
}
