using System;
using System.Linq;
using Supabase.Core.Diagnostics;

namespace Supabase.Postgrest;

/// <summary>
/// The form of a Postgrest request URL that is safe to record in telemetry.
///
/// Postgrest carries column filters and their values in the query string
/// (<c>email=eq.john@doe.com</c>), so every query value is replaced by <c>REDACTED</c> except,
/// on a table call, for the keys that only shape the result (<c>select</c>, <c>order</c>, <c>limit</c>,
/// <c>offset</c>). The query of a function call can carry the function's arguments under any name,
/// so all its values are redacted. Keys are kept. User info and fragment are dropped.
/// </summary>
internal static class RedactedUrl
{
    private const string Redacted = "REDACTED";

    private static readonly string[] ResultShapingKeys = { "select", "order", "limit", "offset" };

    /// <summary>
    /// Returns the URL of a table call with its query values redacted, except those that only shape the result.
    /// </summary>
    /// <param name="uri">The request URI.</param>
    internal static string Of(Uri uri) => Redact(uri, ShapesTheResult);

    /// <summary>
    /// Returns the URL of a function call with every query value redacted.
    /// </summary>
    /// <param name="uri">The request URI.</param>
    internal static string OfFunctionCall(Uri uri) => Redact(uri, _ => false);

    private static string Redact(Uri uri, Func<string, bool> keepsValueOf)
    {
        var query = uri.Query.TrimStart('?');
        var url = UrlSanitizer.Sanitize(uri);
        return query.Length == 0 ? url : $"{url}?{RedactQuery(query, keepsValueOf)}";
    }

    private static string RedactQuery(string query, Func<string, bool> keepsValueOf) =>
        string.Join("&", query.Split('&').Select(pair => RedactPair(pair, keepsValueOf)));

    private static string RedactPair(string pair, Func<string, bool> keepsValueOf)
    {
        var separator = pair.IndexOf('=');
        var key = separator < 0 ? pair : pair.Substring(0, separator);
        return keepsValueOf(key) ? pair : $"{key}={Redacted}";
    }

    private static bool ShapesTheResult(string key) =>
        ResultShapingKeys.Contains(key, StringComparer.Ordinal);
}
