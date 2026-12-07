using System;
using System.Text.Json.Serialization;
using Supabase.Gotrue.Exceptions;
using Supabase.Gotrue.GetAuthorizationDetails;

namespace Supabase.Gotrue.Common;

/// <summary>Where to send the user next after an OAuth authorization was decided, or when it needs no decision.</summary>
public sealed record OAuthRedirect : IOAuthAuthorizationResponse
{
    /// <summary>The URL of the OAuth client the user returns to. It carries the authorization code, or the <c>access_denied</c> error.</summary>
    [JsonPropertyName("redirect_url")]
    public Uri RedirectUrl { get; init; } = null!;

    internal static OAuthRedirect Require(OAuthRedirect? response) =>
        response ?? throw new GotrueException("The auth server returned no OAuth redirect.");
}
