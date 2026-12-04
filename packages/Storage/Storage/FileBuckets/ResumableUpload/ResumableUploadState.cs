namespace Supabase.Storage.FileBuckets.ResumableUpload;

/// <summary>
/// Where a resumable upload is in its life.
/// </summary>
public enum ResumableUploadState
{
    /// <summary>The upload is sending data, or waiting to retry.</summary>
    Running,

    /// <summary>The upload is stopped until <see cref="IResumableUpload.Resume"/> is called. Its record is kept.</summary>
    Paused,

    /// <summary>The object is stored.</summary>
    Completed,

    /// <summary>The upload was cancelled and its server-side upload terminated.</summary>
    Cancelled,

    /// <summary>The upload ended with an error.</summary>
    Failed,
}
