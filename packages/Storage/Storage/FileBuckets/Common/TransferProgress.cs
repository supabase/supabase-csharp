namespace Supabase.Storage.FileBuckets.Common;

/// <summary>
/// How far an upload or a download has got.
/// </summary>
public sealed record TransferProgress
{
    /// <summary>The bytes moved so far.</summary>
    public long BytesTransferred { get; init; }

    /// <summary>The bytes the whole transfer moves, or null when the SDK does not know it. The same in every report of one transfer.</summary>
    public long? TotalBytes { get; init; }
}
