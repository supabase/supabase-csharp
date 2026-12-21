using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Storage.FileBuckets.Common;
using Supabase.Storage.FileBuckets.DownloadStream;
using Supabase.Storage.FileBuckets.ResumableUpload;

namespace Supabase.Storage.Interfaces;

/// <summary>
/// The file operations of one bucket: uploads, downloads, signed URLs, listing, moving, copying and deleting files.
/// Get one from <see cref="IStorageClient{TBucket, TFileObject}.From"/>.
/// </summary>
/// <typeparam name="TFileObject">The model the listing and delete operations return for a file.</typeparam>
/// <example>
/// <code><![CDATA[
/// var avatars = storage.From("avatars");
/// await avatars.Upload("avatar.png", "folder/avatar.png");
/// var bytes = await avatars.DownloadAsync("folder/avatar.png");
/// ]]></code>
/// </example>
public interface IStorageFileApi<TFileObject>
    where TFileObject : FileObject
{
    /// <summary>
    /// The options of the client this bucket was opened from.
    /// </summary>
    ClientOptions Options { get; }
    /// <summary>
    /// Sets a header on every later request of these file operations. Nothing is sent to the service.
    /// </summary>
    /// <remarks>
    /// The header replaces any header of the same name, compared without regard to case, that these file operations
    /// had from their client. An <c>Authorization</c> header set here also wins over
    /// <see cref="ClientOptions.RetrieveAccessToken"/>. Headers that an operation sets for itself, such as the token of
    /// a signed upload URL, and <see cref="FileOptions.Headers"/>, still win over it. The client and the file
    /// operations of other buckets don't send it.
    /// </remarks>
    /// <param name="name">The header name, such as <c>x-request-id</c>.</param>
    /// <param name="value">The header value. An empty value is sent as is.</param>
    /// <returns>These file operations, to chain further calls.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="value"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty or whitespace.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await storage.From("avatars")
    ///     .SetHeader("x-upsert", "true")
    ///     .Upload(bytes, "user-1/avatar.png");
    /// ]]></code>
    /// </example>
    IStorageFileApi<TFileObject> SetHeader(string name, string value);
    /// <summary>
    /// Creates a signed download URL. Favor <see cref="CreateSignedUrlAsync"/>.
    /// </summary>
    /// <param name="path">The file path within the bucket, including the file name (for example, <c>folder/image.png</c>).</param>
    /// <param name="expiresIn">The number of seconds the URL stays valid.</param>
    /// <param name="transformOptions">An image transformation to apply on download. Null downloads the original file.</param>
    /// <param name="options">The download file name and cache nonce to add to the URL.</param>
    /// <returns>The full signed URL.</returns>
    [Obsolete("Favor CreateSignedUrlAsync instead. This member will be removed in v9.")]
    Task<string> CreateSignedUrl(
        string path,
        int expiresIn,
        TransformOptions? transformOptions = null,
        DownloadOptions? options = null
    );
    /// <summary>
    /// Creates a signed download URL, which lets anyone holding it download the file until it expires.
    /// </summary>
    /// <param name="path">The file path within the bucket, including the file name (for example, <c>folder/image.png</c>).</param>
    /// <param name="expiresIn">The number of seconds the URL stays valid, for example <c>60</c> for one minute.</param>
    /// <param name="transformOptions">An image transformation to apply on download. Null downloads the original file.</param>
    /// <param name="downloadOptions">The download file name and cache nonce to add to the URL.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The full signed URL.</returns>
    /// <exception cref="ArgumentException"><paramref name="path"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request or returned no signed URL.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var url = await storage.From("avatars").CreateSignedUrlAsync("folder/avatar.png", 60);
    /// ]]></code>
    /// </example>
    Task<string> CreateSignedUrlAsync(
        string path,
        int expiresIn,
        TransformOptions? transformOptions = null,
        DownloadOptions? downloadOptions = null,
        CancellationToken cancellationToken = default
    );
    /// <summary>
    /// Creates signed download URLs for several files. Favor <see cref="CreateSignedUrlsAsync"/>.
    /// </summary>
    /// <param name="paths">The file paths within the bucket, including the file names.</param>
    /// <param name="expiresIn">The number of seconds the URLs stay valid.</param>
    /// <param name="options">The download file name and cache nonce to add to each URL.</param>
    /// <returns>One entry per path with its full signed URL, or null when the service returns no body.</returns>
    [Obsolete("Favor CreateSignedUrlsAsync instead. This member will be removed in v9.")]
    Task<List<CreateSignedUrlsResponse>?> CreateSignedUrls(
        List<string> paths,
        int expiresIn,
        DownloadOptions? options = null
    );
    /// <summary>
    /// Creates signed download URLs for several files in one request.
    /// </summary>
    /// <param name="paths">The file paths within the bucket, including the file names (for example, <c>folder/image.png</c>).</param>
    /// <param name="expiresIn">The number of seconds the URLs stay valid, for example <c>60</c> for one minute.</param>
    /// <param name="downloadOptions">The download file name and cache nonce to add to each URL.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>One entry per path with its full signed URL, or null when the service returns no body.</returns>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request or returned no signed URL for a path.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var urls = await storage.From("avatars").CreateSignedUrlsAsync(new List<string> { "a.png", "b.png" }, 60);
    /// ]]></code>
    /// </example>
    Task<List<CreateSignedUrlsResponse>?> CreateSignedUrlsAsync(
        List<string> paths,
        int expiresIn,
        DownloadOptions? downloadOptions = null,
        CancellationToken cancellationToken = default
    );
    /// <summary>
    /// Downloads a file from a private bucket into memory. Favor <see cref="DownloadAsync"/>, which reports progress in bytes.
    /// </summary>
    /// <param name="supabasePath">The file path within the bucket.</param>
    /// <param name="onProgress">Receives the percentage of the file downloaded so far.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <param name="cacheNonce">A value appended to the URL to bypass the cache.</param>
    /// <returns>The content of the file.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the download.</exception>
    Task<byte[]> Download(string supabasePath, EventHandler<float>? onProgress = null, CancellationToken cancellationToken = default, string? cacheNonce = null);
    /// <summary>
    /// Downloads a file from a private bucket into memory, optionally transformed. Favor <see cref="DownloadAsync"/>, which reports progress in bytes.
    /// </summary>
    /// <param name="supabasePath">The file path within the bucket.</param>
    /// <param name="transformOptions">An image transformation to apply on the server. Null downloads the original file.</param>
    /// <param name="onProgress">Receives the percentage of the file downloaded so far.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <param name="cacheNonce">A value appended to the URL to bypass the cache.</param>
    /// <returns>The content of the file.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the download.</exception>
    Task<byte[]> Download(
        string supabasePath,
        TransformOptions? transformOptions = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null
    );
    /// <summary>
    /// Downloads a file from a private bucket to a local path. Favor <see cref="DownloadToFileAsync"/>, which reports progress in bytes.
    /// </summary>
    /// <param name="supabasePath">The file path within the bucket.</param>
    /// <param name="localPath">The local file to write. An existing file is overwritten.</param>
    /// <param name="onProgress">Receives the percentage of the file downloaded so far.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <param name="cacheNonce">A value appended to the URL to bypass the cache.</param>
    /// <returns><paramref name="localPath"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the download.</exception>
    Task<string> Download(
        string supabasePath,
        string localPath,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null
    );
    /// <summary>
    /// Downloads a file from a private bucket to a local path, optionally transformed. Favor <see cref="DownloadToFileAsync"/>, which reports progress in bytes.
    /// </summary>
    /// <param name="supabasePath">The file path within the bucket.</param>
    /// <param name="localPath">The local file to write. An existing file is overwritten.</param>
    /// <param name="transformOptions">An image transformation to apply on the server. Null downloads the original file.</param>
    /// <param name="onProgress">Receives the percentage of the file downloaded so far.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <param name="cacheNonce">A value appended to the URL to bypass the cache.</param>
    /// <returns><paramref name="localPath"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the download.</exception>
    Task<string> Download(
        string supabasePath,
        string localPath,
        TransformOptions? transformOptions = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null
    );
    /// <summary>
    /// Downloads a specific version of a file, current or not. Favor <see cref="DownloadSpecificVersionAsync"/>.
    /// </summary>
    /// <param name="supabasePath">The file path within the bucket.</param>
    /// <param name="versionId">The version to download, as <see cref="FileObjectV2.Version"/> reports it.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <returns>The content of that version.</returns>
    [Obsolete("Favor DownloadSpecificVersionAsync instead. This member will be removed in v9.")]
    Task<byte[]> DownloadVersionAsync(string supabasePath, string versionId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Downloads a file as a stream.
    /// </summary>
    /// <param name="supabasePath">The file path within the bucket.</param>
    /// <param name="options">An image transformation, a cache nonce and a progress callback. Null uses none.</param>
    /// <param name="cancellationToken">Token used to cancel the request until the response headers arrive.</param>
    /// <returns>The open download, whose body is read as it arrives. Dispose it to close the connection.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the download.</exception>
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
    /// <param name="supabasePath">The file path within the bucket.</param>
    /// <param name="options">An image transformation, a cache nonce and a progress callback. Null uses none.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <returns>The content of the file.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the download.</exception>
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
    /// <param name="supabasePath">The file path within the bucket.</param>
    /// <param name="localPath">The local file to write. An existing file is overwritten.</param>
    /// <param name="options">An image transformation, a cache nonce and a progress callback. Null uses none.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <returns><paramref name="localPath"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the download.</exception>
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
    /// Downloads a public file into memory, reporting how many bytes have arrived. Does not check that the bucket is public.
    /// </summary>
    /// <param name="supabasePath">The file path within the bucket.</param>
    /// <param name="options">An image transformation, a cache nonce and a progress callback. Null uses none.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <returns>The content of the file.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the download, for example because the bucket is not public.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var bytes = await storage.From("public-images").DownloadPublicAsync("folder/logo.png");
    /// ]]></code>
    /// </example>
    Task<byte[]> DownloadPublicAsync(string supabasePath, DownloadRequestOptions? options = null, CancellationToken cancellationToken = default);
    /// <summary>
    /// Downloads a public file to a local path, reporting how many bytes have arrived. Does not check that the bucket is public.
    /// </summary>
    /// <param name="supabasePath">The file path within the bucket.</param>
    /// <param name="localPath">The local file to write. An existing file is overwritten.</param>
    /// <param name="options">An image transformation, a cache nonce and a progress callback. Null uses none.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <returns><paramref name="localPath"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the download, for example because the bucket is not public.</exception>
    Task<string> DownloadPublicToFileAsync(string supabasePath, string localPath, DownloadRequestOptions? options = null, CancellationToken cancellationToken = default);
    /// <summary>
    /// Downloads a specific version of a file into memory, reporting how many bytes have arrived.
    /// </summary>
    /// <param name="supabasePath">The file path within the bucket.</param>
    /// <param name="versionId">The version to download, as <see cref="FileObjectV2.Version"/> reports it.</param>
    /// <param name="options">A cache nonce and a progress callback. Null uses none.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <returns>The content of that version.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="versionId"/> is null.</exception>
    /// <exception cref="ArgumentException">The options carry an image transformation, which a specific version does not support, or <paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the download.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var info = await storage.From("avatars").InfoAsync("folder/avatar.png");
    /// var bytes = await storage.From("avatars").DownloadSpecificVersionAsync("folder/avatar.png", info!.Version);
    /// ]]></code>
    /// </example>
    Task<byte[]> DownloadSpecificVersionAsync(string supabasePath, string versionId, DownloadRequestOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads a public file into memory, optionally transformed. Does not check that the bucket is public.
    /// Favor <see cref="DownloadPublicAsync"/>, which reports progress in bytes.
    /// </summary>
    /// <param name="supabasePath">The file path within the bucket.</param>
    /// <param name="transformOptions">An image transformation to apply on the server. Null downloads the original file.</param>
    /// <param name="onProgress">Receives the percentage of the file downloaded so far.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <param name="cacheNonce">A value appended to the URL to bypass the cache.</param>
    /// <returns>The content of the file.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the download, for example because the bucket is not public.</exception>
    Task<byte[]> DownloadPublicFile(
        string supabasePath,
        TransformOptions? transformOptions = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null
    );
    /// <summary>
    /// Downloads a public file to a local path, optionally transformed. Does not check that the bucket is public.
    /// Favor <see cref="DownloadPublicToFileAsync"/>, which reports progress in bytes.
    /// </summary>
    /// <param name="supabasePath">The file path within the bucket.</param>
    /// <param name="localPath">The local file to write. An existing file is overwritten.</param>
    /// <param name="transformOptions">An image transformation to apply on the server. Null downloads the original file.</param>
    /// <param name="onProgress">Receives the percentage of the file downloaded so far.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <param name="cacheNonce">A value appended to the URL to bypass the cache.</param>
    /// <returns><paramref name="localPath"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the download, for example because the bucket is not public.</exception>
    Task<string> DownloadPublicFile(
        string supabasePath,
        string localPath,
        TransformOptions? transformOptions = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null
    );
    /// <summary>
    /// Builds the URL of a file in a public bucket. Nothing is sent to the service, and the URL only works when the bucket is public.
    /// </summary>
    /// <remarks>
    /// A <paramref name="transformOptions"/> that sets any field points the URL at the image transformation endpoint.
    /// </remarks>
    /// <param name="path">The file path within the bucket, including the file name (for example, <c>folder/image.png</c>).</param>
    /// <param name="transformOptions">An image transformation to apply on download. Null builds the URL of the original file.</param>
    /// <param name="options">The download file name and cache nonce to add to the URL.</param>
    /// <returns>The public URL of the file.</returns>
    /// <exception cref="ArgumentException"><paramref name="path"/> leaves the bucket.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var url = storage.From("public-images").GetPublicUrl("folder/logo.png", new TransformOptions { Width = 200 });
    /// ]]></code>
    /// </example>
    string GetPublicUrl(
        string path,
        TransformOptions? transformOptions = null,
        DownloadOptions? options = null
    );
    /// <summary>
    /// Lists the files under a path. Favor <see cref="ListAsync"/>.
    /// </summary>
    /// <param name="path">The folder to list. Empty lists the root of the bucket.</param>
    /// <param name="options">Paging, search and sort options. Null lists the first 100 files sorted by name.</param>
    /// <returns>The files and folders under the path, or null when the service returns no body.</returns>
    [Obsolete("Favor ListAsync instead. This member will be removed in v9.")]
    Task<List<TFileObject>?> List(string path = "", SearchOptions? options = null);
    /// <summary>
    /// Lists the files under a path.
    /// </summary>
    /// <param name="path">The folder to list. Empty lists the root of the bucket.</param>
    /// <param name="options">Paging, search and sort options. Null lists the first 100 files sorted by name.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The files and folders under the path, or null when the service returns no body.</returns>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var files = await storage.From("avatars").ListAsync("folder", new SearchOptions { Limit = 20 });
    /// ]]></code>
    /// </example>
    Task<List<TFileObject>?> ListAsync(string path = "", SearchOptions? options = null, CancellationToken cancellationToken = default);
    /// <summary>Lists the objects under a prefix, one page at a time.</summary>
    /// <param name="options">The prefix, page size, cursor, sort and delimiter. Null lists the first page of the whole bucket.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>One page of objects, or null when the service returns no body.</returns>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var options = new SearchV2Options { Prefix = "folder/", Limit = 100 };
    /// SearchV2Result? page;
    /// do
    /// {
    ///     page = await storage.From("avatars").ListV2Async(options);
    ///     foreach (var file in page!.Objects)
    ///         Console.WriteLine(file.Name);
    ///     options.Cursor = page.NextCursor;
    /// }
    /// while (page.HasNext);
    /// ]]></code>
    /// </example>
    Task<SearchV2Result?> ListV2Async(SearchV2Options? options = null, CancellationToken cancellationToken = default);
    /// <summary>
    /// Retrieves the details of a file. Favor <see cref="InfoAsync"/>.
    /// </summary>
    /// <param name="path">The file path within the bucket.</param>
    /// <returns>The details of the file, or null when the service returns no body.</returns>
    [Obsolete("Favor InfoAsync instead. This member will be removed in v9.")]
    Task<FileObjectV2?> Info(string path);
    /// <summary>
    /// Retrieves the details of a file.
    /// </summary>
    /// <param name="path">The file path within the bucket, including the file name (for example, <c>folder/image.png</c>).</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The details of the file, or null when the service returns no body.</returns>
    /// <exception cref="ArgumentException"><paramref name="path"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request, for example because the file does not exist.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var info = await storage.From("avatars").InfoAsync("folder/avatar.png");
    /// Console.WriteLine($"{info!.ContentType}, {info.SizeInBytes} bytes");
    /// ]]></code>
    /// </example>
    Task<FileObjectV2?> InfoAsync(string path, CancellationToken cancellationToken = default);
    /// <summary>
    /// Retrieves the details of a specific version of a file, current or not.
    /// </summary>
    /// <param name="path">The file path within the bucket.</param>
    /// <param name="versionId">The version to describe, as <see cref="FileObjectV2.Version"/> reports it.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The details of that version, or null when the service returns no body.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="versionId"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request, for example because the version does not exist.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var current = await storage.From("avatars").InfoAsync("folder/avatar.png");
    /// var info = await storage.From("avatars").GetVersionInfoAsync("folder/avatar.png", current!.Version);
    /// ]]></code>
    /// </example>
    Task<FileObjectV2?> GetVersionInfoAsync(string path, string versionId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Moves a file. Favor <see cref="MoveAsync"/>.
    /// </summary>
    /// <param name="fromPath">The current file path, including the file name.</param>
    /// <param name="toPath">The new file path, including the file name.</param>
    /// <param name="options">The destination bucket and the source version. Null moves the current version within this bucket.</param>
    /// <returns><c>true</c> once the file has moved. A failure throws instead.</returns>
    [Obsolete("Favor MoveAsync instead. This member will be removed in v9.")]
    Task<bool> Move(string fromPath, string toPath, DestinationOptions? options = null);
    /// <summary>
    /// Moves a file, optionally renaming it or moving it to another bucket.
    /// </summary>
    /// <param name="fromPath">The current file path, including the file name (for example, <c>folder/image.png</c>).</param>
    /// <param name="toPath">The new file path, including the file name (for example, <c>folder/image-new.png</c>).</param>
    /// <param name="options">The destination bucket and the source version. Null moves the current version within this bucket.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns><c>true</c> once the file has moved. A failure throws instead.</returns>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await storage.From("avatars").MoveAsync("folder/avatar.png", "archive/avatar.png");
    /// ]]></code>
    /// </example>
    Task<bool> MoveAsync(string fromPath, string toPath, DestinationOptions? options = null, CancellationToken cancellationToken = default);
    /// <summary>
    /// Copies a file. Favor <see cref="CopyAsync"/>.
    /// </summary>
    /// <param name="fromPath">The path of the file to copy, including the file name.</param>
    /// <param name="toPath">The path of the copy, including the file name.</param>
    /// <param name="options">The destination bucket and the source version. Null copies the current version within this bucket.</param>
    /// <returns><c>true</c> once the file has been copied. A failure throws instead.</returns>
    [Obsolete("Favor CopyAsync instead. This member will be removed in v9.")]
    Task<bool> Copy(string fromPath, string toPath, DestinationOptions? options = null);
    /// <summary>
    /// Copies a file within this bucket or to another bucket.
    /// </summary>
    /// <param name="fromPath">The path of the file to copy, including the file name (for example, <c>folder/image.png</c>).</param>
    /// <param name="toPath">The path of the copy, including the file name (for example, <c>folder/image-copy.png</c>).</param>
    /// <param name="options">The destination bucket and the source version. Null copies the current version within this bucket.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns><c>true</c> once the file has been copied. A failure throws instead.</returns>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await storage.From("avatars").CopyAsync("folder/avatar.png", "avatar.png", new DestinationOptions { DestinationBucket = "backups" });
    /// ]]></code>
    /// </example>
    Task<bool> CopyAsync(string fromPath, string toPath, DestinationOptions? options = null, CancellationToken cancellationToken = default);
    /// <summary>
    /// Deletes a file. Favor <see cref="RemoveAsync(string, CancellationToken)"/>.
    /// </summary>
    /// <param name="path">The file path within the bucket, including the file name.</param>
    /// <returns>The deleted file, or null when nothing was deleted.</returns>
    [Obsolete("Favor RemoveAsync instead. This member will be removed in v9.")]
    Task<TFileObject?> Remove(string path);
#pragma warning disable RS0026 // the overloads differ in their first parameter
    /// <summary>
    /// Deletes a file.
    /// </summary>
    /// <param name="path">The file path within the bucket, including the file name (for example, <c>folder/image.png</c>).</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The deleted file, or null when nothing was deleted.</returns>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await storage.From("avatars").RemoveAsync("folder/avatar.png");
    /// ]]></code>
    /// </example>
    Task<TFileObject?> RemoveAsync(string path, CancellationToken cancellationToken = default);
    /// <summary>
    /// Deletes files. Favor <see cref="RemoveAsync(List{string}, CancellationToken)"/>.
    /// </summary>
    /// <param name="paths">The file paths within the bucket, including the file names.</param>
    /// <returns>The deleted files, or null when the service returns no body.</returns>
    [Obsolete("Favor RemoveAsync instead. This member will be removed in v9.")]
    Task<List<TFileObject>?> Remove(List<string> paths);
    /// <summary>
    /// Deletes files in one request.
    /// </summary>
    /// <param name="paths">The file paths within the bucket, including the file names (for example, <c>folder/image.png</c>).</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The deleted files, or null when the service returns no body.</returns>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var removed = await storage.From("avatars").RemoveAsync(new List<string> { "folder/a.png", "folder/b.png" });
    /// ]]></code>
    /// </example>
    Task<List<TFileObject>?> RemoveAsync(List<string> paths, CancellationToken cancellationToken = default);
#pragma warning restore RS0026
    /// <summary>
    /// Deletes a specific version of a file; deleting the current one makes the previous version current.
    /// </summary>
    /// <param name="path">The file path within the bucket.</param>
    /// <param name="versionId">The version to delete, as <see cref="FileObjectV2.Version"/> reports it.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The deleted version, or null when nothing was deleted.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="versionId"/> is null.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var info = await storage.From("avatars").InfoAsync("folder/avatar.png");
    /// await storage.From("avatars").RemoveVersionAsync("folder/avatar.png", info!.Version);
    /// ]]></code>
    /// </example>
    Task<TFileObject?> RemoveVersionAsync(string path, string versionId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Replaces the file at a path with new bytes. Favor <see cref="UpdateAsync(byte[], string, FileOptions?, EventHandler{float}?, CancellationToken)"/>.
    /// </summary>
    /// <param name="data">The new content of the file.</param>
    /// <param name="supabasePath">The file path within the bucket, such as <c>folder/subfolder/image.png</c>.</param>
    /// <param name="options">The cache control, content type, metadata and extra headers. Null uses the defaults of <see cref="FileOptions"/>.</param>
    /// <param name="onProgress">Receives the percentage of the file sent so far.</param>
    /// <returns>The path of the file prefixed with the bucket id, such as <c>avatars/folder/image.png</c>.</returns>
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
    /// The content type is the one of the extension of <paramref name="supabasePath"/>, unless <see cref="FileOptions.ContentType"/> is set.
    /// </summary>
    /// <param name="data">The new content of the file.</param>
    /// <param name="supabasePath">The file path within the bucket, such as <c>folder/subfolder/image.png</c>.</param>
    /// <param name="options">The cache control, content type, metadata, extra headers and progress callback. Null uses the defaults of <see cref="FileOptions"/>.</param>
    /// <param name="onProgress">Receives the percentage of the file sent so far.</param>
    /// <param name="cancellationToken">Token used to cancel the upload.</param>
    /// <returns>The path of the file prefixed with the bucket id, such as <c>avatars/folder/image.png</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the upload.</exception>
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
    /// <summary>
    /// Replaces the file at a path with a local file. Favor <see cref="UpdateAsync(string, string, FileOptions?, EventHandler{float}?, CancellationToken)"/>.
    /// </summary>
    /// <param name="localFilePath">The local file to send.</param>
    /// <param name="supabasePath">The file path within the bucket, such as <c>folder/subfolder/image.png</c>.</param>
    /// <param name="options">The cache control, content type, metadata and extra headers. Null uses the defaults of <see cref="FileOptions"/>.</param>
    /// <param name="onProgress">Receives the percentage of the file sent so far.</param>
    /// <returns>The path of the file prefixed with the bucket id, such as <c>avatars/folder/image.png</c>.</returns>
    [Obsolete("Favor UpdateAsync instead. This member will be removed in v9.")]
    Task<string> Update(
        string localFilePath,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null
    );
    /// <summary>
    /// Replaces the file at a path with a local file. <see cref="FileOptions.Progress"/> reports how many bytes have been sent.
    /// The content type is the one of the extension of <paramref name="localFilePath"/>, unless <see cref="FileOptions.ContentType"/> is set.
    /// </summary>
    /// <param name="localFilePath">The local file to send.</param>
    /// <param name="supabasePath">The file path within the bucket, such as <c>folder/subfolder/image.png</c>.</param>
    /// <param name="options">The cache control, content type, metadata, extra headers and progress callback. Null uses the defaults of <see cref="FileOptions"/>.</param>
    /// <param name="onProgress">Receives the percentage of the file sent so far.</param>
    /// <param name="cancellationToken">Token used to cancel the upload.</param>
    /// <returns>The path of the file prefixed with the bucket id, such as <c>avatars/folder/image.png</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the upload.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await storage.From("avatars").UpdateAsync("avatar.png", "folder/avatar.png");
    /// ]]></code>
    /// </example>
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
    /// <remarks>
    /// The upload is a single request, so the gateway's request-size limit applies: a larger file fails with a
    /// <see cref="Exceptions.SupabaseStorageException"/> whose reason is <see cref="Exceptions.FailureHint.Reason.EntityTooLarge"/>.
    /// Send large files with <see cref="StartResumableUpload"/>.
    /// </remarks>
    /// <param name="data">The content of the file.</param>
    /// <param name="supabasePath">The file path within the bucket, such as <c>folder/subfolder/image.png</c>. The bucket must exist.</param>
    /// <param name="options">The cache control, content type, upsert flag, metadata, extra headers and progress callback. Null uses the defaults of <see cref="FileOptions"/>.</param>
    /// <param name="onProgress">Receives the percentage of the file sent so far.</param>
    /// <param name="inferContentType">Whether to set the content type from the extension of <paramref name="supabasePath"/>, replacing the one in <paramref name="options"/>.</param>
    /// <param name="cancellationToken">Token used to cancel the upload.</param>
    /// <returns>The path of the file prefixed with the bucket id, such as <c>avatars/folder/image.png</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the upload, for example because the file exists and upsert is off.</exception>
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
    /// <remarks>
    /// The upload is a single request, so the gateway's request-size limit applies: a larger file fails with a
    /// <see cref="Exceptions.SupabaseStorageException"/> whose reason is <see cref="Exceptions.FailureHint.Reason.EntityTooLarge"/>.
    /// Send large files with <see cref="StartResumableUpload"/>.
    /// </remarks>
    /// <param name="localFilePath">The local file to send.</param>
    /// <param name="supabasePath">The file path within the bucket, such as <c>folder/subfolder/image.png</c>. The bucket must exist.</param>
    /// <param name="options">The cache control, content type, upsert flag, metadata, extra headers and progress callback. Null uses the defaults of <see cref="FileOptions"/>.</param>
    /// <param name="onProgress">Receives the percentage of the file sent so far.</param>
    /// <param name="inferContentType">Whether to set the content type from the extension of <paramref name="localFilePath"/>, replacing the one in <paramref name="options"/>.</param>
    /// <param name="cancellationToken">Token used to cancel the upload.</param>
    /// <returns>The path of the file prefixed with the bucket id, such as <c>avatars/folder/image.png</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the upload, for example because the file exists and upsert is off.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await storage.From("avatars").Upload("avatar.png", "folder/avatar.png", new FileOptions { Upsert = true });
    /// ]]></code>
    /// </example>
    Task<string> Upload(
        string localFilePath,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true,
        CancellationToken cancellationToken = default
    );
    /// <summary>
    /// Uploads a local file with the tus resumable protocol, resuming an upload of the same file that was interrupted.
    /// Favor <see cref="StartResumableUpload"/>.
    /// </summary>
    /// <param name="localPath">The local file to send.</param>
    /// <param name="fileName">The file path within the bucket.</param>
    /// <param name="options">The cache control, content type, upsert flag, metadata, extra headers and progress callback.</param>
    /// <param name="onProgress">Receives the percentage of the file sent so far.</param>
    /// <param name="cancellationToken">Token used to cancel the upload.</param>
    /// <returns>A task that completes when the upload has finished.</returns>
    [Obsolete("Favor StartResumableUpload instead. This member will be removed in v9.")]
    Task UploadOrResume(
        string localPath,
        string fileName,
        FileOptions options,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default
    );
    /// <summary>
    /// Uploads bytes with the tus resumable protocol, resuming an upload of the same data that was interrupted.
    /// Favor <see cref="StartResumableUpload"/>.
    /// </summary>
    /// <param name="data">The content of the file.</param>
    /// <param name="fileName">The file path within the bucket.</param>
    /// <param name="options">The cache control, content type, upsert flag, metadata, extra headers and progress callback.</param>
    /// <param name="onProgress">Receives the percentage of the file sent so far.</param>
    /// <param name="cancellationToken">Token used to cancel the upload.</param>
    /// <returns>A task that completes when the upload has finished.</returns>
    [Obsolete("Favor StartResumableUpload instead. This member will be removed in v9.")]
    Task UploadOrResume(
        byte[] data,
        string fileName,
        FileOptions options,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default
    );
    /// <summary>
    /// Uploads bytes with a signed upload URL. Favor <see cref="UploadToSignedUrlAsync(byte[], UploadSignedUrl, FileOptions?, EventHandler{float}?, bool, CancellationToken)"/>.
    /// </summary>
    /// <param name="data">The content of the file.</param>
    /// <param name="url">The signed upload URL from <see cref="CreateUploadSignedUrlAsync"/>.</param>
    /// <param name="options">The cache control, content type, upsert flag, metadata and extra headers. Null uses the defaults of <see cref="FileOptions"/>.</param>
    /// <param name="onProgress">Receives the percentage of the file sent so far.</param>
    /// <param name="inferContentType">Whether to set the content type from the extension of <see cref="UploadSignedUrl.Key"/>, replacing the one in <paramref name="options"/>.</param>
    /// <returns>The path of the file prefixed with the bucket id, such as <c>avatars/folder/image.png</c>.</returns>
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
    /// <param name="data">The content of the file.</param>
    /// <param name="signedUrl">The signed upload URL from <see cref="CreateUploadSignedUrlAsync"/>. Its token authorizes the upload.</param>
    /// <param name="options">The cache control, content type, upsert flag, metadata, extra headers and progress callback. Null uses the defaults of <see cref="FileOptions"/>.</param>
    /// <param name="onProgress">Receives the percentage of the file sent so far.</param>
    /// <param name="inferContentType">Whether to set the content type from the extension of <see cref="UploadSignedUrl.Key"/>, replacing the one in <paramref name="options"/>.</param>
    /// <param name="cancellationToken">Token used to cancel the upload.</param>
    /// <returns>The path of the file prefixed with the bucket id, such as <c>avatars/folder/image.png</c>.</returns>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the upload, for example because the signed URL expired.</exception>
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
    /// <summary>
    /// Uploads a local file with a signed upload URL. Favor <see cref="UploadToSignedUrlAsync(string, UploadSignedUrl, FileOptions?, EventHandler{float}?, bool, CancellationToken)"/>.
    /// </summary>
    /// <param name="localFilePath">The local file to send.</param>
    /// <param name="url">The signed upload URL from <see cref="CreateUploadSignedUrlAsync"/>.</param>
    /// <param name="options">The cache control, content type, upsert flag, metadata and extra headers. Null uses the defaults of <see cref="FileOptions"/>.</param>
    /// <param name="onProgress">Receives the percentage of the file sent so far.</param>
    /// <param name="inferContentType">Whether to set the content type from the extension of <paramref name="localFilePath"/>, replacing the one in <paramref name="options"/>.</param>
    /// <returns>The path of the file prefixed with the bucket id, such as <c>avatars/folder/image.png</c>.</returns>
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
    /// <param name="localFilePath">The local file to send.</param>
    /// <param name="signedUrl">The signed upload URL from <see cref="CreateUploadSignedUrlAsync"/>. Its token authorizes the upload.</param>
    /// <param name="options">The cache control, content type, upsert flag, metadata, extra headers and progress callback. Null uses the defaults of <see cref="FileOptions"/>.</param>
    /// <param name="onProgress">Receives the percentage of the file sent so far.</param>
    /// <param name="inferContentType">Whether to set the content type from the extension of <paramref name="localFilePath"/>, replacing the one in <paramref name="options"/>.</param>
    /// <param name="cancellationToken">Token used to cancel the upload.</param>
    /// <returns>The path of the file prefixed with the bucket id, such as <c>avatars/folder/image.png</c>.</returns>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the upload, for example because the signed URL expired.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var signedUrl = await storage.From("avatars").CreateUploadSignedUrlAsync("folder/avatar.png");
    /// await storage.From("avatars").UploadToSignedUrlAsync("avatar.png", signedUrl);
    /// ]]></code>
    /// </example>
    Task<string> UploadToSignedUrlAsync(
        string localFilePath,
        UploadSignedUrl signedUrl,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true,
        CancellationToken cancellationToken = default
    );
#pragma warning restore RS0026
    /// <summary>
    /// Creates a signed upload URL. Favor <see cref="CreateUploadSignedUrlAsync"/>.
    /// </summary>
    /// <param name="supabasePath">The file path within the bucket, including the file name.</param>
    /// <returns>The signed upload URL with its token and key.</returns>
    [Obsolete("Favor CreateUploadSignedUrlAsync instead. This member will be removed in v9.")]
    Task<UploadSignedUrl> CreateUploadSignedUrl(string supabasePath);
    /// <summary>
    /// Creates a signed upload URL, which lets anyone holding it upload a file to that path without other credentials.
    /// </summary>
    /// <param name="supabasePath">The file path within the bucket, including the file name (for example, <c>folder/image.png</c>).</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The signed upload URL with its token and key, to pass to <c>UploadToSignedUrlAsync</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request or returned a URL without a token.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var signedUrl = await storage.From("avatars").CreateUploadSignedUrlAsync("folder/avatar.png");
    /// ]]></code>
    /// </example>
    Task<UploadSignedUrl> CreateUploadSignedUrlAsync(string supabasePath, CancellationToken cancellationToken = default);
    /// <summary>
    /// Uploads a file, bytes or a stream in chunks with the tus protocol, and returns a handle to pause, resume or cancel it.
    /// The upload starts at once.
    /// </summary>
    /// <remarks>
    /// The content type is taken from the extension of <paramref name="supabasePath"/>. Progress goes to <see cref="FileOptions.Progress"/>
    /// as the offset the server has confirmed. The token cancels the upload and removes its record, as <see cref="IResumableUpload.CancelAsync"/> does.
    /// </remarks>
    /// <param name="source">The file path, bytes or stream to send.</param>
    /// <param name="supabasePath">The file path within the bucket, including the file name.</param>
    /// <param name="options">The cache control, upsert flag, metadata, extra headers and progress callback. Null uses the defaults of <see cref="FileOptions"/>.</param>
    /// <param name="resumableOptions">The chunk size, retry delays and signed upload URL. Null uses the defaults of <see cref="ResumableUploadOptions"/>.</param>
    /// <param name="cancellationToken">Token that cancels the upload.</param>
    /// <returns>The running upload. Await <see cref="IResumableUpload.Completion"/> for its result.</returns>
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
    /// <param name="cancellationToken">Token used to cancel reading the records.</param>
    /// <returns>The records of the unfinished uploads of this bucket. Empty when there are none.</returns>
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
    /// <param name="uploadId">The <see cref="ResumableUploadRecord.UploadId"/> of the upload to resume.</param>
    /// <param name="source">The same file, bytes or stream the upload started with.</param>
    /// <param name="options">Only its progress callback is used.</param>
    /// <param name="resumableOptions">The chunk size, retry delays and signed upload URL. Null uses the defaults of <see cref="ResumableUploadOptions"/>.</param>
    /// <param name="cancellationToken">Token that cancels the upload.</param>
    /// <returns>The running upload. Await <see cref="IResumableUpload.Completion"/> for its result.</returns>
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
    /// <exception cref="ArgumentException"><paramref name="path"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await storage.From("avatars").PurgeCache("folder/avatar.png");
    /// ]]></code>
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
    /// <exception cref="ArgumentException"><paramref name="path"/> leaves the bucket.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service failed for a reason other than a missing file.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var exists = await storage.From("avatars").ExistsAsync("folder/avatar.png");
    /// ]]></code>
    /// </example>
    Task<bool> ExistsAsync(string path, CancellationToken cancellationToken = default);
}
