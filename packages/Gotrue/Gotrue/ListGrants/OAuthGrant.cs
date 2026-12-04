using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Supabase.Gotrue.Common;

namespace Supabase.Gotrue.ListGrants;

/// <summary>An OAuth client the signed-in user authorized.</summary>
public sealed record OAuthGrant
{
    /// <summary>The OAuth client the user authorized.</summary>
    [JsonPropertyName("client")]
    public OAuthAuthorizationClient Client { get; init; } = null!;

    /// <summary>The scopes the user granted to the client.</summary>
    [JsonPropertyName("scopes")]
    public IReadOnlyList<string> Scopes { get; init; } = Array.Empty<string>();

    /// <summary>When the user granted the scopes.</summary>
    [JsonPropertyName("granted_at")]
    public DateTimeOffset GrantedAt { get; init; }
}
