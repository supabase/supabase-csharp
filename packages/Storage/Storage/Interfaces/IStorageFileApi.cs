using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Supabase.Storage.Interfaces;

public interface IStorageFileApi<TFileObject>
    where TFileObject : FileObject
{
    ClientOptions Options { get; }
    Task<string> CreateSignedUrl(
        string path,
        int expiresIn,
        TransformOptions? transformOptions = null,
        DownloadOptions? options = null
    );
    /// <summary>
    /// Creates a signed download URL.
    /// </summary>
    Task<string> CreateSignedUrl(
        string path,
        int expiresIn,
        TransformOptions? transformOptions,
        DownloadOptions? options,
        CancellationToken cancellationToken
    );
    Task<List<CreateSignedUrlsResponse>?> CreateSignedUrls(
        List<string> paths,
        int expiresIn,
        DownloadOptions? options = null
    );
    /// <summary>
    /// Creates signed download URLs.
    /// </summary>
    Task<List<CreateSignedUrlsResponse>?> CreateSignedUrls(
        List<string> paths,
        int expiresIn,
        DownloadOptions? options,
        CancellationToken cancellationToken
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
    /// <example>
    /// <code>
    /// var info = await storage.From("avatars").Info("folder/avatar.png");
    /// var bytes = await storage.From("avatars").DownloadVersionAsync("folder/avatar.png", info!.Version);
    /// </code>
    /// </example>
    Task<byte[]> DownloadVersionAsync(string supabasePath, string versionId, CancellationToken cancellationToken = default);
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
    Task<List<TFileObject>?> List(string path = "", SearchOptions? options = null);
    /// <summary>
    /// Lists the files under a path.
    /// </summary>
    Task<List<TFileObject>?> List(string path, SearchOptions? options, CancellationToken cancellationToken);
    /// <summary>Lists the objects under a prefix, one page at a time.</summary>
    Task<SearchV2Result?> ListV2Async(SearchV2Options? options = null, CancellationToken cancellationToken = default);
    Task<FileObjectV2?> Info(string path);
    /// <summary>
    /// Retrieves the details of a file.
    /// </summary>
    Task<FileObjectV2?> Info(string path, CancellationToken cancellationToken);
    /// <summary>
    /// Retrieves the details of a specific version of a file, current or not.
    /// </summary>
    /// <example>
    /// <code>
    /// var current = await storage.From("avatars").Info("folder/avatar.png");
    /// var info = await storage.From("avatars").GetVersionInfoAsync("folder/avatar.png", current!.Version);
    /// </code>
    /// </example>
    Task<FileObjectV2?> GetVersionInfoAsync(string path, string versionId, CancellationToken cancellationToken = default);
    Task<bool> Move(string fromPath, string toPath, DestinationOptions? options = null);
    /// <summary>
    /// Moves a file.
    /// </summary>
    Task<bool> Move(string fromPath, string toPath, DestinationOptions? options, CancellationToken cancellationToken);
    Task<bool> Copy(string fromPath, string toPath, DestinationOptions? options = null);
    /// <summary>
    /// Copies a file.
    /// </summary>
    Task<bool> Copy(string fromPath, string toPath, DestinationOptions? options, CancellationToken cancellationToken);
    Task<TFileObject?> Remove(string path);
    /// <summary>
    /// Deletes a file.
    /// </summary>
    Task<TFileObject?> Remove(string path, CancellationToken cancellationToken);
    Task<List<TFileObject>?> Remove(List<string> paths);
    /// <summary>
    /// Deletes files.
    /// </summary>
    Task<List<TFileObject>?> Remove(List<string> paths, CancellationToken cancellationToken);
    /// <summary>
    /// Deletes a specific version of a file; deleting the current one makes the previous version current.
    /// </summary>
    /// <example>
    /// <code>
    /// var info = await storage.From("avatars").Info("folder/avatar.png");
    /// await storage.From("avatars").RemoveVersionAsync("folder/avatar.png", info!.Version);
    /// </code>
    /// </example>
    Task<TFileObject?> RemoveVersionAsync(string path, string versionId, CancellationToken cancellationToken = default);
    Task<string> Update(
        byte[] data,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null
    );
    /// <summary>
    /// Replaces an existing file.
    /// </summary>
    Task<string> Update(
        byte[] data,
        string supabasePath,
        FileOptions? options,
        EventHandler<float>? onProgress,
        CancellationToken cancellationToken
    );
    Task<string> Update(
        string localFilePath,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null
    );
    /// <summary>
    /// Replaces an existing file.
    /// </summary>
    Task<string> Update(
        string localFilePath,
        string supabasePath,
        FileOptions? options,
        EventHandler<float>? onProgress,
        CancellationToken cancellationToken
    );
    Task<string> Upload(
        byte[] data,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true,
        CancellationToken cancellationToken = default
    );
    Task<string> Upload(
        string localFilePath,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true,
        CancellationToken cancellationToken = default
    );
    Task UploadOrResume(
        string localPath,
        string fileName,
        FileOptions options,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default
    );
    Task UploadOrResume(
        byte[] data,
        string fileName,
        FileOptions options,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default
    );
    Task<string> UploadToSignedUrl(
        byte[] data,
        UploadSignedUrl url,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true
    );
    /// <summary>
    /// Uploads a file through a signed upload URL.
    /// </summary>
    Task<string> UploadToSignedUrl(
        byte[] data,
        UploadSignedUrl url,
        FileOptions? options,
        EventHandler<float>? onProgress,
        bool inferContentType,
        CancellationToken cancellationToken
    );
    Task<string> UploadToSignedUrl(
        string localFilePath,
        UploadSignedUrl url,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true
    );
    /// <summary>
    /// Uploads a file through a signed upload URL.
    /// </summary>
    Task<string> UploadToSignedUrl(
        string localFilePath,
        UploadSignedUrl url,
        FileOptions? options,
        EventHandler<float>? onProgress,
        bool inferContentType,
        CancellationToken cancellationToken
    );
    Task<UploadSignedUrl> CreateUploadSignedUrl(string supabasePath);
    /// <summary>
    /// Creates a signed upload URL.
    /// </summary>
    Task<UploadSignedUrl> CreateUploadSignedUrl(string supabasePath, CancellationToken cancellationToken);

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
