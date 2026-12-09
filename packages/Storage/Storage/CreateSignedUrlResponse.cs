using System.Text.Json.Serialization;

namespace Supabase.Storage;

/// <summary>
/// A signed download URL the service created.
/// </summary>
public class CreateSignedUrlResponse
{
    /// <summary>
    /// The signed URL. The SDK methods that return this type make it a full URL.
    /// </summary>
    [JsonPropertyName("signedURL")]
    public string? SignedUrl { get; set; }
}

/// <summary>
/// A signed download URL created for one of several files.
/// </summary>
public class CreateSignedUrlsResponse : CreateSignedUrlResponse
{
    /// <summary>
    /// The file path the URL was signed for.
    /// </summary>
    [JsonPropertyName("path")]
    public string? Path { get; set; }
}
