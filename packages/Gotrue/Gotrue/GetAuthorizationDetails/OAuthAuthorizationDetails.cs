using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Supabase.Gotrue.Common;

namespace Supabase.Gotrue.GetAuthorizationDetails;

/// <summary>What an OAuth client asks the signed-in user to consent to.</summary>
public sealed record OAuthAuthorizationDetails : IOAuthAuthorizationResponse
{
    /// <summary>The id to pass to approve or deny the request.</summary>
    [JsonPropertyName("authorization_id")]
    public string AuthorizationId { get; init; } = null!;

    /// <summary>The redirect URI the OAuth client registered, without its query parameters.</summary>
    [JsonPropertyName("redirect_uri")]
    public Uri RedirectUri { get; init; } = null!;

    /// <summary>The OAuth client asking for access.</summary>
    [JsonPropertyName("client")]
    public OAuthAuthorizationClient Client { get; init; } = null!;

    /// <summary>The user the request is for.</summary>
    [JsonPropertyName("user")]
    public OAuthAuthorizationUser User { get; init; } = null!;

    /// <summary>The scopes the OAuth client asks the user to grant.</summary>
    [JsonPropertyName("scope")]
    [JsonConverter(typeof(SpaceSeparatedScopesConverter))]
    public IReadOnlyList<string> Scopes { get; init; } = Array.Empty<string>();
}
