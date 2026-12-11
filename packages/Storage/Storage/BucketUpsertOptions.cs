using System.Collections.Generic;
using System.Text.Json.Serialization;
using Supabase.Core.Attributes;
using Supabase.Storage.FileBuckets.Common;

namespace Supabase.Storage;

/// <summary>
/// The settings of a bucket to create or update.
/// </summary>
public class BucketUpsertOptions
{
    /// <summary>
    /// The visibility of the bucket. Public buckets don't require an authorization token to download objects,
    /// but still require a valid token for all other operations. By default, buckets are private.
    /// </summary>
    [JsonPropertyName("public")]
    public bool Public { get; set; } = false;

    /// <summary>
    /// The maximum size of an uploaded object, such as <c>1kb</c>, <c>50mb</c> or a number of bytes. Null sets no limit on a new bucket and keeps the limit of an updated one.
    /// </summary>
    [JsonPropertyName("file_size_limit")]
    public string? FileSizeLimit { get; set; }

    /// <summary>
    /// The MIME types the bucket accepts on upload, such as <c>image/jpeg</c> or <c>image/*</c>. Not sent when null.
    /// </summary>
    [JsonPropertyName("allowed_mime_types")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? AllowedMimes { get; set; }

    /// <summary>
    /// The versioning status to create the bucket with, or to move it to on an update. Not sent when null.
    /// </summary>
    [ImplementedCapability("storage.file_buckets.bucket_versioning_status")]
    public BucketVersioningStatus? VersioningStatus { get; set; }
}
