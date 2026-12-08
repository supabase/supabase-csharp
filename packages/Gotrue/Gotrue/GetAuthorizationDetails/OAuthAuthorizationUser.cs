using System;
using System.Text.Json.Serialization;

namespace Supabase.Gotrue.GetAuthorizationDetails;

/// <summary>The user an OAuth authorization request is for.</summary>
public sealed record OAuthAuthorizationUser
{
    /// <summary>The id of the user.</summary>
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    /// <summary>The email of the user, when the user has one.</summary>
    [JsonPropertyName("email")]
    public string? Email { get; init; }
}
