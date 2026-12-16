using System.Collections.Generic;

namespace Supabase.AspNetCore.Authentication;

/// <summary>
/// Settings for validating Supabase Auth access tokens. Bind them from a configuration section such as
/// <c>"Supabase": { "Url": "https://xyz.supabase.co" }</c>, or set them in code. They are validated at startup.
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
    /// Legacy: the project's JWT secret, only for a project that still signs access tokens with it (HS256).
    /// Tokens signed with the project's signing keys stay accepted, so set it while the project moves to signing keys
    /// and remove it once tokens signed with the secret have expired. Keep it out of source control. A warning is logged
    /// while it is set.
    /// </summary>
    public string? LegacyJwtSecret { get; set; }
}
