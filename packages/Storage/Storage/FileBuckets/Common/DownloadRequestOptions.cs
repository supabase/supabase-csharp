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
    /// Receives a <see cref="TransferProgress"/> each time bytes reach the caller while an object is downloaded: collected into
    /// memory, written to a file, or read from the stream of <c>DownloadStreamAsync</c>. A report never follows the end, failure
    /// or disposal of the body, and an exception thrown by the callback stops the download. Uploads report through
    /// <see cref="FileOptions.Progress"/>.
    /// </summary>
    public IProgress<TransferProgress>? Progress { get; init; }
}
