using System.Text.Json.Serialization;

namespace Supabase.Storage;

/// <summary>
/// The column and direction a listing is sorted by.
/// </summary>
public class SortBy
{
    /// <summary>
    /// The column to sort by, such as <c>name</c>, <c>updated_at</c> or <c>created_at</c>. Defaults to <c>name</c>.
    /// </summary>
    [JsonPropertyName("column")]
    public string? Column { get; set; } = "name";

    /// <summary>
    /// The sort direction, <c>asc</c> or <c>desc</c>. Defaults to <c>asc</c>.
    /// </summary>
    [JsonPropertyName("order")]
    public string? Order { get; set; } = "asc";
}
