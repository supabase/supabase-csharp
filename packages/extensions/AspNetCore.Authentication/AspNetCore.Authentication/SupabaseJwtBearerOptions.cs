using System.Collections.Generic;

namespace Supabase.AspNetCore.Authentication;

/// <summary>
/// Settings for validating Supabase Auth access tokens. Bind them from a configuration section such as
/// <c>"Supabase": { "Url": "https://xyz.supabase.co", "PublishableKey": "sb_publishable_..." }</c>, or set them in code. They are validated at startup.
/// </summary>
public sealed class SupabaseJwtBearerOptions
{
    /// <summary>
    /// The project's URL, for example <c>https://xyz.supabase.co</c>, or <c>http://127.0.0.1:54321</c> for a local
    /// stack. Required. The signing keys and the issuer are read from the project's Auth server at this address.
    /// </summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>
    /// The audiences a token may carry. When empty, the default, a token must carry <c>authenticated</c>, the audience
    /// Supabase Auth gives signed-in users. Any audience listed here replaces that default.
    /// </summary>
    public IList<string> Audiences { get; } = new List<string>();

    /// <summary>
    /// The project's publishable key, or its legacy anon key. Required. Sent to the project's Auth server when it has to
    /// verify a token itself: one signed with the legacy JWT secret, or with a signing key the API has not fetched yet.
    /// </summary>
    public string PublishableKey { get; set; } = string.Empty;
}
