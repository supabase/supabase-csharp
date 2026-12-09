using Supabase.Core.Attributes;

namespace Supabase.Storage;

/// <summary>
/// Where a file is moved or copied to, and which version of it.
/// </summary>
public class DestinationOptions
{
    /// <summary>
    /// The bucket to move or copy the file to. Leave null to stay in the source bucket.
    /// </summary>
    [ImplementedCapability("storage.file_buckets.copy_cross_bucket")]
    [ImplementedCapability("storage.file_buckets.move_cross_bucket")]
    public string? DestinationBucket { get; set; }

    /// <summary>
    /// The version of the source file to copy or move. Leave null to use the current version.
    /// </summary>
    [ImplementedCapability("storage.file_buckets.copy_specific_version")]
    [ImplementedCapability("storage.file_buckets.move_specific_version")]
    public string? SourceVersionId { get; set; }
}
