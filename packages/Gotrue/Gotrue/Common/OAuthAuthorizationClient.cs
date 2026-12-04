using System;
using System.Text.Json.Serialization;

namespace Supabase.Gotrue.Common;

/// <summary>The OAuth client a user is asked to authorize, or has authorized.</summary>
public sealed record OAuthAuthorizationClient
{
    /// <summary>The id of the OAuth client.</summary>
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    /// <summary>The name of the OAuth client, when it registered one.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>The website of the OAuth client, when it registered one.</summary>
    [JsonPropertyName("uri")]
    public Uri? Uri { get; init; }

    /// <summary>The logo of the OAuth client, when it registered one.</summary>
    [JsonPropertyName("logo_uri")]
    public Uri? LogoUri { get; init; }
}
