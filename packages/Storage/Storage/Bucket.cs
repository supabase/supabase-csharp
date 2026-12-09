using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Serialization;
using Supabase.Core.Attributes;
using Supabase.Storage.FileBuckets.Common;

namespace Supabase.Storage;

/// <summary>
/// A Storage bucket, as the service describes it.
/// </summary>
public class Bucket
{
    /// <summary>
    /// The id of the bucket.
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    /// <summary>
    /// The name of the bucket.
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>
    /// The id of the user who owns the bucket.
    /// </summary>
    [JsonPropertyName("owner")]
    public string? Owner { get; set; }

    /// <summary>
    /// When the bucket was created.
    /// </summary>
    [JsonPropertyName("created_at")]
    public DateTime? CreatedAt { get; set; }

    /// <summary>
    /// When the bucket was last updated.
    /// </summary>
    [JsonPropertyName("updated_at")]
    public DateTime? UpdatedAt { get; set; }

    /// <summary>
    /// The visibility of the bucket. Public buckets don't require an authorization token to download objects,
    /// but still require a valid token for all other operations. By default, buckets are private.
    /// </summary>
    [JsonPropertyName("public")]
    public bool Public { get; set; }

    /// <summary>
    /// Maximum allowed object size in bytes, or null when the bucket has no limit.
    /// </summary>
    [JsonPropertyName("file_size_limit")]
    public long? FileSizeLimitInBytes { get; set; }

    /// <summary>
    /// Maximum allowed object size in bytes as a string, or null when the bucket has no limit.
    /// </summary>
    /// <remarks>
    /// Non-numeric strings assigned to this property are mapped to null.
    /// </remarks>
    [JsonIgnore]
    [Obsolete("Use FileSizeLimitInBytes instead. FileSizeLimit will be removed in the next major version.")]
    public string? FileSizeLimit
    {
        get => this.FileSizeLimitInBytes?.ToString(CultureInfo.InvariantCulture);
        set => this.FileSizeLimitInBytes = long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
    }

    /// <summary>
    /// The MIME types the bucket accepts on upload, such as <c>image/jpeg</c> or <c>image/*</c>. Null when every type is accepted.
    /// </summary>
    [JsonPropertyName("allowed_mime_types")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? AllowedMimes { get; set; }

    /// <summary>
    /// The versioning status the service reports for the bucket, or null when it reports none.
    /// </summary>
    [ImplementedCapability("storage.file_buckets.bucket_versioning_status")]
    [JsonPropertyName("versioning_status")]
    public BucketVersioningStatus? VersioningStatus { get; set; }
}
