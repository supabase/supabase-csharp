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
    /// Receives the bytes sent so far and the total when it is known, while the upload runs.
    /// The SDK calls it from the thread that sends the bytes, and never after the upload has returned or failed.
    /// An exception it throws stops the upload.
    /// </summary>
    [JsonIgnore]
    [ImplementedCapability("storage.file_buckets.transfer_progress")]
    public IProgress<TransferProgress>? Progress { get; set; }
}
