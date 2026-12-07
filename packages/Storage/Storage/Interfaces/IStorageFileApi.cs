using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Storage.FileBuckets.Common;
using Supabase.Storage.FileBuckets.DownloadStream;
using Supabase.Storage.FileBuckets.ResumableUpload;

namespace Supabase.Storage.Interfaces;

public interface IStorageFileApi<TFileObject>
    where TFileObject : FileObject
{
    ClientOptions Options { get; }
    [Obsolete("Favor CreateSignedUrlAsync instead. This member will be removed in v9.")]
    Task<string> CreateSignedUrl(
        string path,
        int expiresIn,
        TransformOptions? transformOptions = null,
        DownloadOptions? options = null
    );
    /// <summary>
    /// Creates a signed download URL.
    /// </summary>
    Task<string> CreateSignedUrlAsync(
        string path,
        int expiresIn,
        TransformOptions? transformOptions = null,
        DownloadOptions? downloadOptions = null,
        CancellationToken cancellationToken = default
    );
    [Obsolete("Favor CreateSignedUrlsAsync instead. This member will be removed in v9.")]
    Task<List<CreateSignedUrlsResponse>?> CreateSignedUrls(
        List<string> paths,
        int expiresIn,
        DownloadOptions? options = null
    );
    /// <summary>
    /// Creates signed download URLs.
    /// </summary>
    Task<List<CreateSignedUrlsResponse>?> CreateSignedUrlsAsync(
        List<string> paths,
        int expiresIn,
        DownloadOptions? downloadOptions = null,
        CancellationToken cancellationToken = default
    );
    Task<byte[]> Download(string supabasePath, EventHandler<float>? onProgress = null, CancellationToken cancellationToken = default, string? cacheNonce = null);
    Task<byte[]> Download(
        string supabasePath,
        TransformOptions? transformOptions = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null
    );
    Task<string> Download(
        string supabasePath,
        string localPath,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null
    );
    Task<string> Download(
        string supabasePath,
        string localPath,
        TransformOptions? transformOptions = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null
    );
    /// <summary>
    /// Downloads a specific version of a file, current or not.
    /// </summary>
    [Obsolete("Favor DownloadSpecificVersionAsync instead. This member will be removed in v9.")]
    Task<byte[]> DownloadVersionAsync(string supabasePath, string versionId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Downloads a file as a stream.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// using var download = await storage.From("videos").DownloadStreamAsync("movies/trailer.mp4");
    /// await download.SaveAsync("trailer.mp4");
    /// ]]></code>
    /// </example>
    /// <example>
    /// Reporting how many bytes the caller has read:
    /// <code><![CDATA[
    /// var options = new DownloadRequestOptions
    /// {
    ///     Progress = new Progress<TransferProgress>(p =>
    ///     {
    ///         var total = p.TotalBytes?.ToString() ?? "an unknown number of";
    ///         Console.WriteLine($"{p.BytesTransferred} of {total} bytes");
    ///     }),
    /// };
    /// using var download = await storage.From("videos").DownloadStreamAsync("movies/trailer.mp4", options);
    /// await download.SaveAsync("trailer.mp4");
    /// ]]></code>
    /// </example>
    Task<FileDownload> DownloadStreamAsync(string supabasePath, DownloadRequestOptions? options = null, CancellationToken cancellationToken = default);
    /// <summary>
    /// Downloads a file from a private bucket into memory, reporting how many bytes have arrived.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// var options = new DownloadRequestOptions { Progress = new Progress<TransferProgress>(p => Console.WriteLine($"{p.BytesTransferred} of {p.TotalBytes}")) };
    /// var bytes = await storage.From("videos").DownloadAsync("movies/trailer.mp4", options);
    /// ]]></code>
    /// </example>
    Task<byte[]> DownloadAsync(string supabasePath, DownloadRequestOptions? options = null, CancellationToken cancellationToken = default);
    /// <summary>
    /// Downloads a file from a private bucket to a local path, reporting how many bytes have arrived.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// var options = new DownloadRequestOptions
    /// {
    ///     Progress = new Progress<TransferProgress>(p =>
    ///     {
    ///         var total = p.TotalBytes?.ToString() ?? "an unknown number of";
    ///         Console.WriteLine($"{p.BytesTransferred} of {total} bytes");
    ///     }),
    /// };
    /// await storage.From("videos").DownloadToFileAsync("movies/trailer.mp4", "trailer.mp4", options);
    /// ]]></code>
    /// </example>
    Task<string> DownloadToFileAsync(string supabasePath, string localPath, DownloadRequestOptions? options = null, CancellationToken cancellationToken = default);
    /// <summary>
    /// Downloads a public file into memory, reporting how many bytes have arrived.
    /// </summary>
    Task<byte[]> DownloadPublicAsync(string supabasePath, DownloadRequestOptions? options = null, CancellationToken cancellationToken = default);
    /// <summary>
    /// Downloads a public file to a local path, reporting how many bytes have arrived.
    /// </summary>
    Task<string> DownloadPublicToFileAsync(string supabasePath, string localPath, DownloadRequestOptions? options = null, CancellationToken cancellationToken = default);
    /// <summary>
    /// Downloads a specific version of a file into memory, reporting how many bytes have arrived.
    /// </summary>
    /// <exception cref="ArgumentException">The options carry an image transformation, which a specific version does not support.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var info = await storage.From("avatars").InfoAsync("folder/avatar.png");
    /// var bytes = await storage.From("avatars").DownloadSpecificVersionAsync("folder/avatar.png", info!.Version);
    /// ]]></code>
    /// </example>
    Task<byte[]> DownloadSpecificVersionAsync(string supabasePath, string versionId, DownloadRequestOptions? options = null, CancellationToken cancellationToken = default);

    Task<byte[]> DownloadPublicFile(
        string supabasePath,
        TransformOptions? transformOptions = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null
    );
    Task<string> DownloadPublicFile(
        string supabasePath,
        string localPath,
        TransformOptions? transformOptions = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null
    );
    string GetPublicUrl(
        string path,
        TransformOptions? transformOptions = null,
        DownloadOptions? options = null
    );
    [Obsolete("Favor ListAsync instead. This member will be removed in v9.")]
    Task<List<TFileObject>?> List(string path = "", SearchOptions? options = null);
    /// <summary>
    /// Lists the files under a path.
    /// </summary>
    Task<List<TFileObject>?> ListAsync(string path = "", SearchOptions? options = null, CancellationToken cancellationToken = default);
    /// <summary>Lists the objects under a prefix, one page at a time.</summary>
    Task<SearchV2Result?> ListV2Async(SearchV2Options? options = null, CancellationToken cancellationToken = default);
    [Obsolete("Favor InfoAsync instead. This member will be removed in v9.")]
    Task<FileObjectV2?> Info(string path);
    /// <summary>
    /// Retrieves the details of a file.
    /// </summary>
    Task<FileObjectV2?> InfoAsync(string path, CancellationToken cancellationToken = default);
    /// <summary>
    /// Retrieves the details of a specific version of a file, current or not.
    /// </summary>
    /// <example>
    /// <code>
    /// var current = await storage.From("avatars").InfoAsync("folder/avatar.png");
    /// var info = await storage.From("avatars").GetVersionInfoAsync("folder/avatar.png", current!.Version);
    /// </code>
    /// </example>
    Task<FileObjectV2?> GetVersionInfoAsync(string path, string versionId, CancellationToken cancellationToken = default);
    [Obsolete("Favor MoveAsync instead. This member will be removed in v9.")]
    Task<bool> Move(string fromPath, string toPath, DestinationOptions? options = null);
    /// <summary>
    /// Moves a file.
    /// </summary>
    Task<bool> MoveAsync(string fromPath, string toPath, DestinationOptions? options = null, CancellationToken cancellationToken = default);
    [Obsolete("Favor CopyAsync instead. This member will be removed in v9.")]
    Task<bool> Copy(string fromPath, string toPath, DestinationOptions? options = null);
    /// <summary>
    /// Copies a file.
    /// </summary>
    Task<bool> CopyAsync(string fromPath, string toPath, DestinationOptions? options = null, CancellationToken cancellationToken = default);
    [Obsolete("Favor RemoveAsync instead. This member will be removed in v9.")]
    Task<TFileObject?> Remove(string path);
#pragma warning disable RS0026 // the overloads differ in their first parameter
    /// <summary>
    /// Deletes a file.
    /// </summary>
    Task<TFileObject?> RemoveAsync(string path, CancellationToken cancellationToken = default);
    [Obsolete("Favor RemoveAsync instead. This member will be removed in v9.")]
    Task<List<TFileObject>?> Remove(List<string> paths);
    /// <summary>
    /// Deletes files.
    /// </summary>
    Task<List<TFileObject>?> RemoveAsync(List<string> paths, CancellationToken cancellationToken = default);
#pragma warning restore RS0026
    /// <summary>
    /// Deletes a specific version of a file; deleting the current one makes the previous version current.
    /// </summary>
    /// <example>
    /// <code>
    /// var info = await storage.From("avatars").InfoAsync("folder/avatar.png");
    /// await storage.From("avatars").RemoveVersionAsync("folder/avatar.png", info!.Version);
    /// </code>
    /// </example>
    Task<TFileObject?> RemoveVersionAsync(string path, string versionId, CancellationToken cancellationToken = default);
    [Obsolete("Favor UpdateAsync instead. This member will be removed in v9.")]
    Task<string> Update(
        byte[] data,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null
    );
#pragma warning disable RS0026 // the overloads differ in their first parameter
    /// <summary>
    /// Replaces the file at a path with new bytes. <see cref="FileOptions.Progress"/> reports how many bytes have been sent.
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
    /// await storage.From("videos").UpdateAsync(bytes, "movies/trailer.mp4", options);
    /// ]]></code>
    /// </example>
    Task<string> UpdateAsync(
        byte[] data,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default
    );
    [Obsolete("Favor UpdateAsync instead. This member will be removed in v9.")]
    Task<string> Update(
        string localFilePath,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null
    );
    /// <summary>
    /// Replaces the file at a path with a local file. <see cref="FileOptions.Progress"/> reports how many bytes have been sent.
    /// </summary>
    Task<string> UpdateAsync(
        string localFilePath,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default
    );
#pragma warning restore RS0026
    /// <summary>
    /// Uploads bytes to a bucket. <see cref="FileOptions.Progress"/> reports how many bytes have been sent.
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
    Task<string> Upload(
        byte[] data,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true,
        CancellationToken cancellationToken = default
    );
    /// <summary>
    /// Uploads a local file to a bucket. <see cref="FileOptions.Progress"/> reports how many bytes have been sent.
    /// </summary>
    Task<string> Upload(
        string localFilePath,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true,
        CancellationToken cancellationToken = default
    );
    [Obsolete("Favor StartResumableUpload instead. This member will be removed in v9.")]
    Task UploadOrResume(
        string localPath,
        string fileName,
        FileOptions options,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default
    );
    [Obsolete("Favor StartResumableUpload instead. This member will be removed in v9.")]
    Task UploadOrResume(
        byte[] data,
        string fileName,
        FileOptions options,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default
    );
    [Obsolete("Favor UploadToSignedUrlAsync instead. This member will be removed in v9.")]
    Task<string> UploadToSignedUrl(
        byte[] data,
        UploadSignedUrl url,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true
    );
#pragma warning disable RS0026 // the overloads differ in their first parameter
    /// <summary>
    /// Uploads bytes with a signed upload URL. <see cref="FileOptions.Progress"/> reports how many bytes have been sent.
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
    /// await storage.From("videos").UploadToSignedUrlAsync(bytes, signedUrl, options);
    /// ]]></code>
    /// </example>
    Task<string> UploadToSignedUrlAsync(
        byte[] data,
        UploadSignedUrl signedUrl,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true,
        CancellationToken cancellationToken = default
    );
    [Obsolete("Favor UploadToSignedUrlAsync instead. This member will be removed in v9.")]
    Task<string> UploadToSignedUrl(
        string localFilePath,
        UploadSignedUrl url,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true
    );
    /// <summary>
    /// Uploads a local file with a signed upload URL. <see cref="FileOptions.Progress"/> reports how many bytes have been sent.
    /// </summary>
    Task<string> UploadToSignedUrlAsync(
        string localFilePath,
        UploadSignedUrl signedUrl,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true,
        CancellationToken cancellationToken = default
    );
#pragma warning restore RS0026
    [Obsolete("Favor CreateUploadSignedUrlAsync instead. This member will be removed in v9.")]
    Task<UploadSignedUrl> CreateUploadSignedUrl(string supabasePath);
    /// <summary>
    /// Creates a signed upload URL.
    /// </summary>
    Task<UploadSignedUrl> CreateUploadSignedUrlAsync(string supabasePath, CancellationToken cancellationToken = default);
    /// <summary>
    /// Uploads a file, bytes or a stream in chunks with the tus protocol, and returns a handle to pause, resume or cancel it.
    /// The upload starts at once.
    /// </summary>
    /// <remarks>
    /// The content type is taken from the extension of <paramref name="supabasePath"/>. Progress goes to <see cref="FileOptions.Progress"/>
    /// as the offset the server has confirmed. The token cancels the upload and removes its record, as <see cref="IResumableUpload.CancelAsync"/> does.
    /// </remarks>
    /// <exception cref="ArgumentException">The path or an option is not valid, or the stream cannot be read and repositioned.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var options = new FileOptions
    /// {
    ///     Upsert = true,
    ///     Progress = new Progress<TransferProgress>(p => Console.WriteLine($"{p.BytesTransferred} of {p.TotalBytes} bytes")),
    /// };
    /// var upload = storage.From("videos").StartResumableUpload("trailer.mp4", "movies/trailer.mp4", options);
    /// var result = await upload.Completion;
    /// ]]></code>
    /// </example>
    IResumableUpload StartResumableUpload(ResumableUploadSource source, string supabasePath, FileOptions? options = null, ResumableUploadOptions? resumableOptions = null, CancellationToken cancellationToken = default);
    /// <summary>
    /// Lists the unfinished resumable uploads of this bucket that the SDK still has a record of, for instance after the process restarted.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// var unfinished = await storage.From("videos").ListResumableUploadsAsync();
    /// foreach (var record in unfinished)
    ///     Console.WriteLine($"{record.UploadId}: {record.ObjectPath}, {record.Size} bytes");
    /// ]]></code>
    /// </example>
    Task<IReadOnlyList<ResumableUploadRecord>> ListResumableUploadsAsync(CancellationToken cancellationToken = default);
    /// <summary>
    /// Picks an unfinished upload up again from the offset the server confirms. The file is supplied again and must have the size recorded.
    /// </summary>
    /// <remarks>
    /// Only <see cref="FileOptions.Progress"/> of <paramref name="options"/> is used; the rest comes from the record.
    /// A signed upload needs its <see cref="ResumableUploadOptions.SignedUrl"/> again.
    /// </remarks>
    /// <exception cref="ArgumentException">No unfinished upload of this bucket has that id, or the source is not the size recorded.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var record = (await storage.From("videos").ListResumableUploadsAsync()).First();
    /// var upload = await storage.From("videos").ResumeResumableUploadAsync(record.UploadId, "trailer.mp4");
    /// var result = await upload.Completion;
    /// ]]></code>
    /// </example>
    Task<IResumableUpload> ResumeResumableUploadAsync(string uploadId, ResumableUploadSource source, FileOptions? options = null, ResumableUploadOptions? resumableOptions = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Purges the CDN cache for a single object. Requires a service-role key.
    /// </summary>
    /// <param name="path">The object path within the bucket to purge.</param>
    /// <param name="options">
    /// When <see cref="PurgeCacheOptions.Transformations"/> is <c>true</c>, only the transformed
    /// variants are purged; otherwise every cached version is purged.
    /// </param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The service acknowledgement of the purge.</returns>
    /// <example>
    /// <code>
    /// await storage.From("avatars").PurgeCache("folder/avatar.png");
    /// </code>
    /// </example>
    Task<GenericResponse?> PurgeCache(string path, PurgeCacheOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>Checks whether a file exists by reading its metadata.</summary>
    /// <remarks>
    /// Returns <c>false</c> only for the <c>NoSuchKey</c> error code or an HTTP 404 without an error code.
    /// Other failures, including <c>InvalidJWT</c>, <c>NoSuchBucket</c> and network errors, throw.
    /// </remarks>
    /// <param name="path">The file path within the bucket, including the file name (for example, <c>folder/image.png</c>).</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns><c>true</c> if the file exists, <c>false</c> if the key does not exist.</returns>
    /// <example>
    /// <code><![CDATA[
    /// var exists = await storage.From("avatars").ExistsAsync("folder/avatar.png");
    /// ]]></code>
    /// </example>
    Task<bool> ExistsAsync(string path, CancellationToken cancellationToken = default);
}
