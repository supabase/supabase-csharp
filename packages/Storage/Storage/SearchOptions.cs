using System.Text.Json.Serialization;
using Supabase.Core.Attributes;
using Supabase.Storage.FileBuckets.Common;

namespace Supabase.Storage;

/// <summary>
/// The paging, search and sort options of <see cref="Interfaces.IStorageFileApi{TFileObject}.ListAsync"/>.
/// </summary>
public class SearchOptions
{
    /// <summary>
    /// The maximum number of files to return. Defaults to 100.
    /// </summary>
    [JsonPropertyName("limit")]
    public int Limit { get; set; } = 100;

    /// <summary>
    /// The number of files to skip, for paging.
    /// </summary>
    [JsonPropertyName("offset")]
    public int Offset { get; set; } = 0;

    /// <summary>
    /// Only files whose name contains this text. Empty lists every file.
    /// </summary>
    [JsonPropertyName("search")]
    public string Search { get; set; } = string.Empty;

    /// <summary>
    /// The column and direction to sort by. Defaults to <c>name</c> ascending.
    /// </summary>
    [JsonPropertyName("sortBy")]
    public SortBy SortBy { get; set; } = new SortBy { Column = "name", Order = "asc" };

    /// <summary>
    /// Whether earlier versions of objects are listed. Not sent when null, and the service then leaves them out.
    /// </summary>
    [ImplementedCapability("storage.file_buckets.list_file_versions")]
    [JsonPropertyName("noncurrentVersions")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ListingFilter? NoncurrentVersions { get; set; }

    /// <summary>
    /// Whether the markers left by deleting a versioned object are listed. Not sent when null, and the service then leaves them out.
    /// </summary>
    [ImplementedCapability("storage.file_buckets.list_file_versions")]
    [JsonPropertyName("deleteMarkers")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ListingFilter? DeleteMarkers { get; set; }
}
