using System;
using System.Collections.Generic;

namespace Supabase.Storage.FileBuckets.ResumableUpload;

/// <summary>
/// What the SDK keeps of an unfinished resumable upload so it can be picked up again, for instance after the process restarts.
/// </summary>
public sealed record ResumableUploadRecord
{
    /// <summary>The id the SDK gave the upload.</summary>
    public required string UploadId { get; init; }

    /// <summary>The URL the server answered the creation with.</summary>
    public required Uri UploadUrl { get; init; }

    /// <summary>The bucket the object goes to.</summary>
    public required string BucketId { get; init; }

    /// <summary>The path of the object in the bucket.</summary>
    public required string ObjectPath { get; init; }

    /// <summary>The size of the file in bytes.</summary>
    public long Size { get; init; }

    /// <summary>Whether the upload may replace an existing object.</summary>
    public bool Upsert { get; init; }

    /// <summary>The values the creation sent in <c>Upload-Metadata</c>.</summary>
    public required IReadOnlyDictionary<string, string> Metadata { get; init; }

    /// <summary>When the upload was created.</summary>
    public DateTimeOffset CreatedAt { get; init; }
}
