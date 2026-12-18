using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Supabase.Core.Attributes;
using Supabase.Storage.FileBuckets.Common;

namespace Supabase.Storage;

/// <summary>
/// The settings of an upload.
/// </summary>
public class FileOptions
{
    private string? contentType;

    /// <summary>
    /// The number of seconds the file may be cached, sent as <c>Cache-Control: max-age</c>. Defaults to <c>3600</c>.
    /// </summary>
    [JsonPropertyName("cacheControl")]
    [ImplementedCapability("storage.file_buckets.upload_with_metadata")]
    public string CacheControl { get; set; } = "3600";

    /// <summary>
    /// The MIME type of the file. Defaults to <c>text/plain;charset=UTF-8</c>. An upload that infers the content type replaces it with the type of the file extension. An update uses the type of the file extension unless this is set.
    /// </summary>
    [JsonPropertyName("contentType")]
    [ImplementedCapability("storage.file_buckets.upload_with_metadata")]
    public string ContentType
    {
        get => this.contentType ?? "text/plain;charset=UTF-8";
        set => this.contentType = value;
    }

    internal string ContentTypeFor(string path) => this.contentType ?? MimeMapping.MimeUtility.GetMimeMapping(path);

    /// <summary>
    /// Whether to overwrite a file that already exists at the path. When false, uploading to an existing path fails.
    /// </summary>
    [JsonPropertyName("upsert")]
    public bool Upsert { get; set; }

    /// <summary>
    /// The value of the <c>x-duplex</c> header. Not sent when null.
    /// </summary>
    [JsonPropertyName("duplex")]
    public string? Duplex { get; set; }

    /// <summary>
    /// Custom metadata to store with the file. Not sent when null.
    /// </summary>
    [JsonPropertyName("metadata")]
    [ImplementedCapability("storage.file_buckets.upload_with_metadata")]
    public Dictionary<string, string>? Metadata { get; set; }

    /// <summary>
    /// Extra headers to send with the upload.
    /// </summary>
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
