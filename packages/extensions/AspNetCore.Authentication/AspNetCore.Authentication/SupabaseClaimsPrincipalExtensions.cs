using System;
using System.Security.Claims;
using System.Text.Json;

namespace Supabase.AspNetCore.Authentication;

/// <summary>
/// Reads what a Supabase Auth access token says about the signed-in user.
/// </summary>
/// <example>
/// <code><![CDATA[
/// app.MapGet("/orders", (ClaimsPrincipal user, ShopDb db) =>
///     db.Orders.Where(order => order.CustomerId == user.GetSupabaseUserId()))
///     .RequireAuthorization();
/// ]]></code>
/// </example>
public static class SupabaseClaimsPrincipalExtensions
{
    private const string EmptyMetadata = "{}";

    private static readonly JsonSerializerOptions MetadataSerialization = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// The Supabase user's id: the token's <c>sub</c> claim, the same id as in <c>auth.users</c> and <c>auth.uid()</c>.
    /// </summary>
    /// <param name="user">The request's user.</param>
    /// <returns>The user's id.</returns>
    /// <exception cref="InvalidOperationException">The user has no Supabase user id: the request was not authenticated, so the endpoint needs <c>RequireAuthorization()</c> or <c>[Authorize]</c>.</exception>
    public static Guid GetSupabaseUserId(this ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Guid.TryParse(user.FindFirst(SupabaseClaimNames.Subject)?.Value, out var id)
            ? id
            : throw new InvalidOperationException(
                "The user has no Supabase user id: the request was not authenticated with a Supabase access token. Protect the endpoint with RequireAuthorization() or [Authorize].");
    }

    /// <summary>
    /// Whether the user is a Supabase user who signed in anonymously (Supabase anonymous sign-in). Such users hold valid
    /// access tokens; <see cref="SupabasePolicies.NonAnonymousUser"/> keeps them out. This is not ASP.NET Core's
    /// "anonymous": a request with no signed-in user returns <see langword="false"/>, so check that the user is
    /// authenticated first.
    /// </summary>
    /// <param name="user">The request's user.</param>
    /// <returns><see langword="true"/> when the token's <c>is_anonymous</c> claim is true; otherwise <see langword="false"/>.</returns>
    public static bool IsAnonymousSupabaseUser(this ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return bool.TryParse(user.FindFirst(SupabaseClaimNames.IsAnonymous)?.Value, out var anonymous) && anonymous;
    }

    /// <summary>
    /// The user's <c>app_metadata</c>: data only the server can change, such as the sign-in providers.
    /// </summary>
    /// <param name="user">The request's user.</param>
    /// <returns>The metadata object, empty when the token carries none.</returns>
    /// <exception cref="JsonException">The claim is not JSON.</exception>
    public static JsonElement GetAppMetadata(this ClaimsPrincipal user) => ReadMetadata(user, SupabaseClaimNames.AppMetadata);

    /// <summary>
    /// The user's <c>app_metadata</c> as <typeparamref name="T"/>: data only the server can change, such as the
    /// sign-in providers. Property names match the claim's keys in snake_case (<c>FullName</c> reads <c>full_name</c>);
    /// use <c>[JsonPropertyName]</c> for any other key.
    /// </summary>
    /// <typeparam name="T">The type to read the metadata as.</typeparam>
    /// <param name="user">The request's user.</param>
    /// <returns>The metadata, read from an empty object when the token carries none.</returns>
    /// <exception cref="JsonException">The claim is not JSON, or does not fit <typeparamref name="T"/>.</exception>
    public static T? GetAppMetadata<T>(this ClaimsPrincipal user) => DeserializeMetadata<T>(user, SupabaseClaimNames.AppMetadata);

    /// <summary>
    /// The user's <c>user_metadata</c>: data the user can change themselves, so never use it for authorization.
    /// </summary>
    /// <param name="user">The request's user.</param>
    /// <returns>The metadata object, empty when the token carries none.</returns>
    /// <exception cref="JsonException">The claim is not JSON.</exception>
    public static JsonElement GetUserMetadata(this ClaimsPrincipal user) => ReadMetadata(user, SupabaseClaimNames.UserMetadata);

    /// <summary>
    /// The user's <c>user_metadata</c> as <typeparamref name="T"/>: data the user can change themselves, so never use
    /// it for authorization. Property names match the claim's keys in snake_case (<c>FullName</c> reads <c>full_name</c>);
    /// use <c>[JsonPropertyName]</c> for any other key.
    /// </summary>
    /// <typeparam name="T">The type to read the metadata as.</typeparam>
    /// <param name="user">The request's user.</param>
    /// <returns>The metadata, read from an empty object when the token carries none.</returns>
    /// <exception cref="JsonException">The claim is not JSON, or does not fit <typeparamref name="T"/>.</exception>
    public static T? GetUserMetadata<T>(this ClaimsPrincipal user) => DeserializeMetadata<T>(user, SupabaseClaimNames.UserMetadata);

    private static JsonElement ReadMetadata(ClaimsPrincipal user, string claimType)
    {
        using var metadata = JsonDocument.Parse(MetadataJson(user, claimType));
        return metadata.RootElement.Clone();
    }

    private static T? DeserializeMetadata<T>(ClaimsPrincipal user, string claimType) =>
        JsonSerializer.Deserialize<T>(MetadataJson(user, claimType), MetadataSerialization);

    private static string MetadataJson(ClaimsPrincipal user, string claimType)
    {
        ArgumentNullException.ThrowIfNull(user);
        return user.FindFirst(claimType)?.Value ?? EmptyMetadata;
    }
}
