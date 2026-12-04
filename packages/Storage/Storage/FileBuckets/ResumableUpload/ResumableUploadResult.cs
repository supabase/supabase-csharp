namespace Supabase.Storage.FileBuckets.ResumableUpload;

/// <summary>
/// The object a finished resumable upload stored.
/// </summary>
public sealed record ResumableUploadResult
{
    /// <summary>The bucket and path of the object, as <c>bucket/path</c>.</summary>
    public required string Path { get; init; }

    /// <summary>The id of the object, or null when the server did not send one.</summary>
    public string? ObjectId { get; init; }

    /// <summary>The id of the version the upload created, or null when the server did not send one.</summary>
    public string? VersionId { get; init; }
}
