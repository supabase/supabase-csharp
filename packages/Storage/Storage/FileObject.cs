using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Supabase.Core.Attributes;

namespace Supabase.Storage;

/// <summary>
/// A file or folder in a bucket, as a listing or a delete returns it.
/// </summary>
public class FileObject
{
    /// <summary>
    /// Whether this entry is a folder. A folder has a name but no id or timestamps.
    /// </summary>
    public bool IsFolder => !string.IsNullOrEmpty(this.Name) && this.Id == null && this.CreatedAt == null && this.UpdatedAt == null;

    /// <summary>
    /// The name of the file or folder. In a listing without a delimiter it is the full path within the bucket.
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>The name relative to the listed prefix. Null unless listed with a delimiter.</summary>
    [JsonPropertyName("key")]
    public string? Key { get; set; }

    /// <summary>
    /// The id of the bucket that holds the file.
    /// </summary>
    [JsonPropertyName("bucket_id")]
    public string? BucketId { get; set; }

    /// <summary>
    /// The id of the user who owns the file.
    /// </summary>
    [JsonPropertyName("owner")]
    public string? Owner { get; set; }

    /// <summary>
    /// The id of the file. Null for a folder.
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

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

    /// <summary>The version of the object. Null when the service does not report one.</summary>
    [ImplementedCapability("storage.file_buckets.list_file_versions")]
    [JsonPropertyName("version")]
    public string? Version { get; set; }

    /// <summary>When this version stopped being the current one, or null while it is current.</summary>
    [ImplementedCapability("storage.file_buckets.list_file_versions")]
    [JsonPropertyName("archived_at")]
    public DateTimeOffset? ArchivedAt { get; set; }

    /// <summary>Whether this entry marks a deleted object rather than holding its contents.</summary>
    [ImplementedCapability("storage.file_buckets.list_file_versions")]
    [JsonPropertyName("is_delete_marker")]
    public bool? IsDeleteMarker { get; set; }

    /// <summary>Whether the object was written while the bucket kept versions.</summary>
    [ImplementedCapability("storage.file_buckets.list_file_versions")]
    [JsonPropertyName("is_versioned")]
    public bool? IsVersioned { get; set; }

    /// <summary>
    /// The metadata the service keeps for the file, such as its size, MIME type and cache control.
    /// </summary>
    [JsonPropertyName("metadata")]
    public Dictionary<string, object> MetaData = new Dictionary<string, object>();

    /// <summary>
    /// The bucket that holds the file, when the service includes it.
    /// </summary>
    [JsonPropertyName("buckets")]
    public Bucket? Buckets { get; set; }
}
