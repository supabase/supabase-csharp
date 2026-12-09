using System;
namespace Supabase.Postgrest.Extensions;

/// <summary>
/// Reads parts of a request URL.
/// </summary>
public static class UriExtensions
{
    /// <summary>
    /// Returns the URL without its query string or fragment: the scheme, host, port and path.
    /// </summary>
    /// <param name="uri">The URL to read.</param>
    /// <returns>The URL up to the end of its path.</returns>
    public static string GetInstanceUrl(this Uri uri) =>
        uri.GetLeftPart(UriPartial.Authority) + uri.LocalPath;
}
