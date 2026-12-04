using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Supabase.Core.Attributes;
using Supabase.Storage.FileBuckets.Common;

namespace Supabase.Storage;

public class FileOptions
{
    [JsonPropertyName("cacheControl")]
    [ImplementedCapability("storage.file_buckets.upload_with_metadata")]
    public string CacheControl { get; set; } = "3600";

    [JsonPropertyName("contentType")]
    [ImplementedCapability("storage.file_buckets.upload_with_metadata")]
    public string ContentType { get; set; } = "text/plain;charset=UTF-8";

    [JsonPropertyName("upsert")]
    public bool Upsert { get; set; }

    [JsonPropertyName("duplex")]
    public string? Duplex { get; set; }

    [JsonPropertyName("metadata")]
    [ImplementedCapability("storage.file_buckets.upload_with_metadata")]
    public Dictionary<string, string>? Metadata { get; set; }

    [JsonPropertyName("headers")]
    public Dictionary<string, string>? Headers { get; set; }

    /// <summary>
    /// Receives a <see cref="TransferProgress"/> each time bytes are handed to the HTTP stack while an object is uploaded.
    /// A resumable upload reports the offset the server has confirmed. A report never follows the end of the upload, and an
    /// exception thrown by the callback stops it. Downloads report through <see cref="DownloadRequestOptions.Progress"/>.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// var options = new FileOptions
    /// {
    ///     Progress = new Progress<TransferProgress>(p =>
    ///     {
    ///         var total = p.TotalBytes?.ToString() ?? "an unknown number of";
    ///         Console.WriteLine($"{p.BytesTransferred} of {total} bytes");
    ///     }),
    /// };
    /// await storage.From("videos").Upload(bytes, "movies/trailer.mp4", options);
    /// ]]></code>
    /// </example>
    [JsonIgnore]
    [ImplementedCapability("storage.file_buckets.transfer_progress")]
    public IProgress<TransferProgress>? Progress { get; set; }
}
