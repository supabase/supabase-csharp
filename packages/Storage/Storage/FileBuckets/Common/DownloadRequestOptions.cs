using System;

namespace Supabase.Storage.FileBuckets.Common;

/// <summary>
/// The optional settings of a download.
/// </summary>
public sealed record DownloadRequestOptions
{
    /// <summary>An image transformation to apply on the server.</summary>
    public TransformOptions? Transform { get; init; }

    /// <summary>A value appended to the URL to bypass the cache.</summary>
    public string? CacheNonce { get; init; }

    /// <summary>
    /// Receives the bytes moved so far and the total when it is known, while the download runs.
    /// The SDK calls it from the thread that moves the bytes, and never after the download has ended.
    /// An exception it throws stops the download.
    /// </summary>
    public IProgress<TransferProgress>? Progress { get; init; }
}
