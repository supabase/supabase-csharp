using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Supabase.Core.Attributes;

namespace Supabase.Storage;

/// <summary>
/// The details of a file, as <see cref="Interfaces.IStorageFileApi{TFileObject}.InfoAsync"/> returns them.
/// </summary>
public class FileObjectV2
{

    /// <summary>
    /// The id of the file.
    /// </summary>
    [JsonPropertyName("id")]
    public string Id { get; set; }

    /// <summary>
    /// The version of the file, to pass to the methods that act on a specific version.
    /// </summary>
    [JsonPropertyName("version")]
    public string Version { get; set; }

    /// <summary>When this version stopped being the current one, or null while it is current.</summary>
    [ImplementedCapability("storage.file_buckets.file_info_specific_version")]
    [JsonPropertyName("archived_at")]
    public DateTimeOffset? ArchivedAt { get; set; }

    /// <summary>Whether this version marks a deleted object rather than holding its contents.</summary>
    [ImplementedCapability("storage.file_buckets.file_info_specific_version")]
    [JsonPropertyName("is_delete_marker")]
    public bool? IsDeleteMarker { get; set; }

    /// <summary>Whether the object was written while the bucket kept versions.</summary>
    [ImplementedCapability("storage.file_buckets.file_info_specific_version")]
    [JsonPropertyName("is_versioned")]
    public bool? IsVersioned { get; set; }

    /// <summary>
    /// The path of the file within its bucket.
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>
    /// The id of the bucket that holds the file.
    /// </summary>
    [JsonPropertyName("bucket_id")]
    public string? BucketId { get; set; }

    /// <summary>
    /// When the file was last updated.
    /// </summary>
    [JsonPropertyName("updated_at")]
    public DateTime? UpdatedAt { get; set; }

    /// <summary>
    /// When the file was created.
    /// </summary>
    [JsonPropertyName("created_at")]
    public DateTime? CreatedAt { get; set; }

    /// <summary>
    /// When the file was last read.
    /// </summary>
    [JsonPropertyName("last_accessed_at")]
    public DateTime? LastAccessedAt { get; set; }

    /// <summary>
    /// Object size in bytes. Unlike <see cref="Size"/>, this can represent objects larger than 2 GiB.
    /// </summary>
    [JsonPropertyName("size")]
    public long? SizeInBytes { get; set; }

    /// <summary>
    /// Object size in bytes, or null when it exceeds <see cref="int.MaxValue"/>.
    /// </summary>
    [JsonIgnore]
    [Obsolete("Use SizeInBytes instead; Size cannot represent objects larger than 2 GiB.")]
    public int? Size
    {
        get => this.SizeInBytes is > int.MaxValue ? null : (int?) this.SizeInBytes;
        set => this.SizeInBytes = value;
    }

    /// <summary>
    /// The <c>Cache-Control</c> value the file is served with.
    /// </summary>
    [JsonPropertyName("cache_control")]
    public string? CacheControl { get; set; }

    /// <summary>
    /// The MIME type of the file.
    /// </summary>
    [JsonPropertyName("content_type")]
    public string? ContentType { get; set; }

    /// <summary>
    /// The entity tag of the file content.
    /// </summary>
    [JsonPropertyName("etag")]
    public string? Etag { get; set; }

    /// <summary>
    /// When the file content was last modified.
    /// </summary>
    [JsonPropertyName("last_modified")]
    public DateTime? LastModified { get; set; }

    /// <summary>
    /// The custom metadata stored with the file, as set through <see cref="FileOptions.Metadata"/>.
    /// </summary>
    [JsonPropertyName("metadata")]
    public Dictionary<string, string>? Metadata { get; set; }
}
