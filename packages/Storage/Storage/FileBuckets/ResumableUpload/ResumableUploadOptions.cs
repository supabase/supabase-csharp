using System;
using System.Collections.Generic;

namespace Supabase.Storage.FileBuckets.ResumableUpload;

/// <summary>
/// How a resumable upload sends its chunks and retries a failed one.
/// </summary>
public sealed record ResumableUploadOptions
{
    /// <summary>
    /// The size of every chunk but the last, in bytes. Hosted Supabase requires 6 MiB, which is the default; change it only
    /// to match a self-hosted server configured with another <c>TUS_PART_SIZE</c>.
    /// </summary>
    public int ChunkSize { get; init; } = 6 * 1024 * 1024;

    /// <summary>
    /// The wait before each successive retry of a failed chunk. When the list is used up the upload fails with the last error.
    /// </summary>
    public IReadOnlyList<TimeSpan> RetryDelays { get; init; } = new[]
    {
        TimeSpan.Zero,
        TimeSpan.FromSeconds(3),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(10),
        TimeSpan.FromSeconds(20),
    };

    /// <summary>
    /// The longest a chunk may keep failing, counted from its first failure. A successful chunk resets it.
    /// </summary>
    public TimeSpan RetryBudget { get; init; } = TimeSpan.FromSeconds(120);

    /// <summary>
    /// A signed upload URL from <c>CreateUploadSignedUrlAsync</c>. The upload then needs no session, and the URL fixes whether it may replace an object.
    /// </summary>
    public UploadSignedUrl? SignedUrl { get; init; }
}
