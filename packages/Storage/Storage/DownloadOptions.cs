using Supabase.Core.Attributes;

namespace Supabase.Storage;

/// <summary>
/// Asks the browser to download a file instead of showing it, and bypasses the cache, through the query string of a URL.
/// </summary>
public class DownloadOptions
{
    /// <summary>
    /// Downloads the file under its original name.
    /// </summary>
    public static readonly DownloadOptions UseOriginalFileName = new DownloadOptions { FileName = "" };

    /// <summary>
    /// The name to download the file under. Null shows the file instead of downloading it, and empty downloads it under its
    /// original name, as <see cref="UseOriginalFileName"/> does.
    /// </summary>
    public string? FileName { get; set; }

    /// <summary>
    /// A value appended to the URL to bypass the cache.
    /// </summary>
    [ImplementedCapability("storage.file_buckets.url_cache_nonce")]
    public string? CacheNonce { get; set; }
}
