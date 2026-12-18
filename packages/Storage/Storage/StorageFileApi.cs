using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using BirdMessenger.Collections;
using Supabase.Core.Attributes;
using Supabase.Storage.Common;
using Supabase.Storage.Exceptions;
using Supabase.Storage.Extensions;
using Supabase.Storage.FileBuckets.Common;
using Supabase.Storage.FileBuckets.DownloadStream;
using Supabase.Storage.FileBuckets.ResumableUpload;
using Supabase.Storage.Interfaces;
using Supabase.Storage.Responses;
using Supabase.Storage.SetHeader;

namespace Supabase.Storage;

/// <inheritdoc />
public class StorageFileApi : IStorageFileApi<FileObject>
{
    /// <summary>
    /// Serializes <see cref="TransformOptions"/> with its <see cref="TransformOptions.ResizeType"/>
    /// enum rendered as its lowercase wire token (e.g. <c>cover</c>) rather than a number — matching
    /// the previous Newtonsoft.Json <c>StringEnumConverter</c>. The enum member names map one-to-one
    /// to their camel-cased wire values, so the built-in converter reproduces the exact output the
    /// approval snapshots pin. Relaxed escaping mirrors the package-wide options.
    /// </summary>
    private static readonly JsonSerializerOptions TransformSerializerOptions = new JsonSerializerOptions
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <inheritdoc />
    public ClientOptions Options { get; protected set; }
    /// <summary>
    /// The base URL of the Storage service, such as <c>https://project.supabase.co/storage/v1</c>.
    /// </summary>
    protected string Url { get; set; }
    /// <summary>
    /// The headers sent with every request of this bucket.
    /// </summary>
    protected Dictionary<string, string> Headers { get; set; }
    /// <summary>
    /// The id of the bucket the file operations act on.
    /// </summary>
    protected string? BucketId { get; set; }

    /// <summary>
    /// <see cref="Headers"/> with lowercased names, sent with uploads.
    /// </summary>
    protected readonly Header StorageHeader = new();

    private readonly HttpClient requestClient;
    private readonly HttpClient uploadClient;
    private readonly HttpClient downloadClient;
    private readonly object headersGate = new();

    /// <summary>
    /// Creates the file operations of a bucket. Favor <see cref="Client.From"/>, which shares the client's HTTP clients.
    /// </summary>
    /// <param name="url">The base URL of the Storage service, such as <c>https://project.supabase.co/storage/v1</c>.</param>
    /// <param name="bucketId">The id of the bucket.</param>
    /// <param name="options">The client options. Null uses the defaults of <see cref="ClientOptions"/>.</param>
    /// <param name="headers">The headers to send with every request, such as <c>apikey</c> and <c>Authorization</c>.</param>
    // Resolves the HttpClients only after Options has settled to its final, caller-supplied value — a
    // previous version resolved these before a chained-from ctor's `this.Options = options` ran, so a
    // custom ClientOptions' timeouts/injected clients were silently ignored in favor of a throwaway
    // default ClientOptions().
    public StorageFileApi(
        string url,
        string bucketId,
        ClientOptions? options,
        Dictionary<string, string>? headers = null
    )
    {
        this.Url = url;
        this.BucketId = bucketId;
        this.Options = options ?? new ClientOptions();
        this.Headers = headers ?? new Dictionary<string, string>();
        this.StorageHeader.Add(this.Headers);

        this.requestClient = Helpers.ResolveRequestClient(this.Options);
        this.uploadClient = Helpers.ResolveUploadClient(this.Options);
        this.downloadClient = Helpers.ResolveDownloadClient(this.Options);
    }

    // Used by Client.From, so every bucket shares the clients the Client already resolved.
    internal StorageFileApi(
        string url,
        string bucketId,
        ClientOptions options,
        Dictionary<string, string> headers,
        HttpClient requestClient,
        HttpClient uploadClient,
        HttpClient downloadClient
    )
    {
        this.Url = url;
        this.BucketId = bucketId;
        this.Options = options;
        this.Headers = headers;
        this.StorageHeader.Add(this.Headers);

        this.requestClient = requestClient;
        this.uploadClient = uploadClient;
        this.downloadClient = downloadClient;
    }

    /// <summary>
    /// Creates the file operations of a bucket with the default <see cref="ClientOptions"/>. Favor <see cref="Client.From"/>,
    /// which shares the client's HTTP clients.
    /// </summary>
    /// <param name="url">The base URL of the Storage service, such as <c>https://project.supabase.co/storage/v1</c>.</param>
    /// <param name="headers">The headers to send with every request, such as <c>apikey</c> and <c>Authorization</c>.</param>
    /// <param name="bucketId">The id of the bucket.</param>
    public StorageFileApi(
        string url,
        Dictionary<string, string>? headers = null,
        string? bucketId = null
    )
    {
        this.Url = url;
        this.BucketId = bucketId;
        this.Options = new ClientOptions();
        this.Headers = headers ?? new Dictionary<string, string>();
        this.StorageHeader.Add(this.Headers);

        this.requestClient = Helpers.ResolveRequestClient(this.Options);
        this.uploadClient = Helpers.ResolveUploadClient(this.Options);
        this.downloadClient = Helpers.ResolveDownloadClient(this.Options);
    }

    /// <inheritdoc />
    public IStorageFileApi<FileObject> SetHeader(string name, string value)
    {
        lock (this.headersGate)
            this.Headers = HeaderOverrides.CarriedBy(this.Headers).With(name, value).AppliedTo(this.Headers);

        return this;
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.get_public_url", "Transform + download options present. Footgun: passing an empty TransformOptions() routes to the image-render endpoint instead of the plain object URL.")]
    public string GetPublicUrl(
        string path,
        TransformOptions? transformOptions,
        DownloadOptions? downloadOptions = null
    )
    {
        var queryParams = HttpUtility.ParseQueryString(string.Empty);

        if (downloadOptions != null)
            queryParams.Add(downloadOptions.ToQueryCollection());

        if (transformOptions is null or { IsEmpty: true })
        {
            var queryParamsString = queryParams.ToString();
            return $"{this.Url}/object/public/{this.EscapeForRequestUrl(path, nameof(path))}?{queryParamsString}";
        }

        queryParams.Add(transformOptions.ToQueryCollection());
        var builder = new UriBuilder($"{this.Url}/render/image/public/{this.EscapeForRequestUrl(path, nameof(path))}")
        {
            Query = queryParams.ToString(),
        };

        return builder.ToString();
    }

    /// <inheritdoc />
    [Obsolete("Favor CreateSignedUrlAsync instead. This member will be removed in v9.")]
    public Task<string> CreateSignedUrl(
        string path,
        int expiresIn,
        TransformOptions? transformOptions = null,
        DownloadOptions? downloadOptions = null
    ) => this.CreateSignedUrlAsync(path, expiresIn, transformOptions, downloadOptions);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.create_signed_url")]
    public async Task<string> CreateSignedUrlAsync(
        string path,
        int expiresIn,
        TransformOptions? transformOptions = null,
        DownloadOptions? downloadOptions = null,
        CancellationToken cancellationToken = default
    )
    {
        var body = new Dictionary<string, object?> { { "expiresIn", expiresIn } };
        var url = $"{this.Url}/object/sign/{this.EscapeForRequestUrl(path, nameof(path))}";

        if (transformOptions is { IsEmpty: false })
        {
            var transformOptionsJson = JsonSerializer.Serialize(
                transformOptions,
                TransformSerializerOptions
            );
            var transformOptionsObj = JsonSerializer.Deserialize<Dictionary<string, object>>(
                transformOptionsJson,
                Helpers.SerializerOptions
            );
            body.Add("transform", transformOptionsObj);
        }

        var response = await Helpers.MakeRequestAsync<CreateSignedUrlResponse>(
            this.requestClient,
            this.Options,
            HttpMethod.Post,
            url,
            body,
            this.Headers,
            cancellationToken
        ).ConfigureAwait(false);

        if (response == null || string.IsNullOrEmpty(response.SignedUrl))
            throw new SupabaseStorageException(
                $"Signed Url for {path} returned empty, do you have permission?"
            );

        var downloadQueryParams = downloadOptions?.ToQueryCollection().ToString();
        var downloadSeparator = string.IsNullOrEmpty(downloadQueryParams) ? "" : "&";
        return $"{this.Url}{response.SignedUrl}{downloadSeparator}{downloadQueryParams}";
    }

    /// <inheritdoc />
    [Obsolete("Favor CreateSignedUrlsAsync instead. This member will be removed in v9.")]
    public Task<List<CreateSignedUrlsResponse>?> CreateSignedUrls(
        List<string> paths,
        int expiresIn,
        DownloadOptions? downloadOptions = null
    ) => this.CreateSignedUrlsAsync(paths, expiresIn, downloadOptions);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.create_signed_urls")]
    public async Task<List<CreateSignedUrlsResponse>?> CreateSignedUrlsAsync(
        List<string> paths,
        int expiresIn,
        DownloadOptions? downloadOptions = null,
        CancellationToken cancellationToken = default
    )
    {
        var body = new Dictionary<string, object>
        {
            { "expiresIn", expiresIn },
            { "paths", paths },
        };
        var response = await Helpers.MakeRequestAsync<List<CreateSignedUrlsResponse>>(
            this.requestClient,
            this.Options,
            HttpMethod.Post,
            $"{this.Url}/object/sign/{this.BucketId}",
            body,
            this.Headers,
            cancellationToken
        ).ConfigureAwait(false);

        var downloadQueryParams = downloadOptions?.ToQueryCollection().ToString();
        var downloadSeparator = string.IsNullOrEmpty(downloadQueryParams) ? "" : "&";
        if (response != null)
        {
            foreach (var item in response)
            {
                if (string.IsNullOrEmpty(item.SignedUrl))
                    throw new SupabaseStorageException(
                        $"Signed Url for {item.Path} returned empty, do you have permission?"
                    );

                item.SignedUrl = $"{this.Url}{item.SignedUrl}{downloadSeparator}{downloadQueryParams}";
            }
        }

        return response;
    }

    /// <inheritdoc />
    [Obsolete("Favor ListAsync instead. This member will be removed in v9.")]
    public Task<List<FileObject>?> List(string path = "", SearchOptions? options = null) => this.ListAsync(path, options);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.list_files")]
    [ImplementedCapability("storage.file_buckets.request_cancellation", "Every bucket and file request accepts a CancellationToken.")]
    public async Task<List<FileObject>?> ListAsync(string path = "", SearchOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new SearchOptions();

        var json = JsonSerializer.Serialize(options, Helpers.SerializerOptions);
        var body = JsonSerializer.Deserialize<Dictionary<string, object>>(json, Helpers.SerializerOptions);

        if (body != null)
            body.Add("prefix", string.IsNullOrEmpty(path) ? "" : path);

        var response = await Helpers.MakeListingRequestAsync<List<FileObject>>(
            this.requestClient,
            this.Options,
            $"{this.Url}/object/list/{this.BucketId}",
            body,
            this.Headers,
            cancellationToken
        ).ConfigureAwait(false);

        return response;
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.list_files")]
    public Task<SearchV2Result?> ListV2Async(SearchV2Options? options = null, CancellationToken cancellationToken = default) =>
        Helpers.MakeListingRequestAsync<SearchV2Result>(
            this.requestClient,
            this.Options,
            $"{this.Url}/object/list-v2/{this.BucketId}",
            options ?? new SearchV2Options(),
            this.Headers,
            cancellationToken
        );

    /// <inheritdoc />
    [Obsolete("Favor InfoAsync instead. This member will be removed in v9.")]
    public Task<FileObjectV2?> Info(string path) => this.InfoAsync(path);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.file_info")]
    public async Task<FileObjectV2?> InfoAsync(string path, CancellationToken cancellationToken = default)
    {
        var response = await Helpers.MakeRequestAsync<FileObjectV2>(
            this.requestClient,
            this.Options,
            HttpMethod.Get,
            $"{this.Url}/object/info/{this.EscapeForRequestUrl(path, nameof(path))}",
            null,
            this.Headers,
            cancellationToken
        ).ConfigureAwait(false);

        return response;
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.file_info_specific_version")]
    public Task<FileObjectV2?> GetVersionInfoAsync(string path, string versionId, CancellationToken cancellationToken = default)
    {
        if (versionId is null)
            throw new ArgumentNullException(nameof(versionId));
        var url = $"{this.Url}/object/info/{this.EscapeForRequestUrl(path, nameof(path))}?versionId={Uri.EscapeDataString(versionId)}";
        return Helpers.MakeRequestAsync<FileObjectV2>(this.requestClient, this.Options, HttpMethod.Get, url, null, this.Headers, cancellationToken);
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.upload", "File-path and byte[] overloads; onProgress + FileOptions (content-type, cache-control, upsert).")]
    public async Task<string> Upload(
        string localFilePath,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true,
        CancellationToken cancellationToken = default
    )
    {
        options ??= new FileOptions();

        if (inferContentType)
            options.ContentType = MimeMapping.MimeUtility.GetMimeMapping(localFilePath);

        var result = await this.UploadOrUpdate(localFilePath, supabasePath, options, onProgress, cancellationToken).ConfigureAwait(false);
        return result;
    }

    /// <summary>
    /// Uploads bytes to a bucket, with the content type taken from the extension of <paramref name="supabasePath"/>.
    /// <see cref="FileOptions.Progress"/> reports how many bytes have been sent.
    /// </summary>
    /// <remarks>
    /// The upload is a single request, so the gateway's request-size limit applies: a larger file fails with a
    /// <see cref="SupabaseStorageException"/> whose reason is <see cref="FailureHint.Reason.EntityTooLarge"/>.
    /// Send large files with <see cref="StartResumableUpload"/>.
    /// </remarks>
    /// <param name="data">The content of the file.</param>
    /// <param name="supabasePath">The file path within the bucket, such as <c>folder/subfolder/image.png</c>. The bucket must exist.</param>
    /// <param name="options">The cache control, upsert flag, metadata, extra headers and progress callback. Null uses the defaults of <see cref="FileOptions"/>.</param>
    /// <param name="onProgress">Receives the percentage of the file sent so far.</param>
    /// <param name="cancellationToken">Token used to cancel the upload.</param>
    /// <returns>The path of the file prefixed with the bucket id, such as <c>avatars/folder/image.png</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="supabasePath"/> leaves the bucket.</exception>
    /// <exception cref="SupabaseStorageException">The service rejected the upload, for example because the file exists and upsert is off.</exception>
    public Task<string> Upload(
        byte[] data,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default
    ) => this.Upload(data, supabasePath, options, onProgress, true, cancellationToken);

    /// <inheritdoc />
    public async Task<string> Upload(
        byte[] data,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true,
        CancellationToken cancellationToken = default
    )
    {
        options ??= new FileOptions();

        if (inferContentType)
            options.ContentType = MimeMapping.MimeUtility.GetMimeMapping(supabasePath);

        var result = await this.UploadOrUpdate(data, supabasePath, options, onProgress, cancellationToken).ConfigureAwait(false);
        return result;
    }

    /// <inheritdoc />
    [Obsolete("Favor UploadToSignedUrlAsync instead. This member will be removed in v9.")]
    public Task<string> UploadToSignedUrl(
        string localFilePath,
        UploadSignedUrl signedUrl,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true
    ) => this.UploadToSignedUrlAsync(localFilePath, signedUrl, options, onProgress, inferContentType);

#pragma warning disable RS0026 // the overloads differ in their first parameter
    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.upload_with_signed_url")]
    public async Task<string> UploadToSignedUrlAsync(
        string localFilePath,
        UploadSignedUrl signedUrl,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true,
        CancellationToken cancellationToken = default
    )
    {
        options ??= new FileOptions();

        if (inferContentType)
            options.ContentType = MimeMapping.MimeUtility.GetMimeMapping(localFilePath);

        var headers = new Header();
        headers.Add(this.UploadHeaders());
        headers.Add("Authorization", $"Bearer {signedUrl.Token}");
        headers.Add("cache-control", $"max-age={options.CacheControl}");
        headers.Add("content-type", options.ContentType);

        if (options.Upsert)
            headers.Add("x-upsert", options.Upsert.ToString().ToLower());

        if (options.Metadata != null)
            headers.Add("x-metadata", ParseMetadata(options.Metadata));

        options.Headers?.ToList().ForEach(x => headers.Add(x.Key, x.Value));

        var progress = new Progress<float>();

        if (onProgress != null)
            progress.ProgressChanged += onProgress;

        await this.uploadClient.UploadFileAsync(
            signedUrl.SignedUrl,
            localFilePath,
            headers.Get(),
            progress,
            cancellationToken,
            tracePropagation: this.Options.TracePropagation,
            transferProgress: options.Progress,
            method: HttpMethod.Put
        ).ConfigureAwait(false);

        return this.GetFinalPath(signedUrl.Key);
    }

    /// <inheritdoc />
    [Obsolete("Favor UploadToSignedUrlAsync instead. This member will be removed in v9.")]
    public Task<string> UploadToSignedUrl(
        byte[] data,
        UploadSignedUrl signedUrl,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true
    ) => this.UploadToSignedUrlAsync(data, signedUrl, options, onProgress, inferContentType);

    /// <inheritdoc />
    public async Task<string> UploadToSignedUrlAsync(
        byte[] data,
        UploadSignedUrl signedUrl,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        bool inferContentType = true,
        CancellationToken cancellationToken = default
    )
    {
        options ??= new FileOptions();

        if (inferContentType)
            options.ContentType = MimeMapping.MimeUtility.GetMimeMapping(signedUrl.Key);

        var headers = new Header();
        headers.Add(this.UploadHeaders());
        headers.Add("Authorization", $"Bearer {signedUrl.Token}");
        headers.Add("cache-control", $"max-age={options.CacheControl}");
        headers.Add("content-type", options.ContentType);

        if (options.Upsert)
            headers.Add("x-upsert", options.Upsert.ToString().ToLower());

        if (options.Metadata != null)
            headers.Add("x-metadata", ParseMetadata(options.Metadata));

        options.Headers?.ToList().ForEach(x => headers.Add(x.Key, x.Value));

        var progress = new Progress<float>();

        if (onProgress != null)
            progress.ProgressChanged += onProgress;

        await this.uploadClient.UploadBytesAsync(
            signedUrl.SignedUrl,
            data,
            headers.Get(),
            progress,
            cancellationToken,
            tracePropagation: this.Options.TracePropagation,
            transferProgress: options.Progress,
            method: HttpMethod.Put
        ).ConfigureAwait(false);

        return this.GetFinalPath(signedUrl.Key);
    }
#pragma warning restore RS0026

    /// <inheritdoc />
    [Obsolete("Favor UpdateAsync instead. This member will be removed in v9.")]
    public Task<string> Update(
        string localFilePath,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null
    ) => this.UpdateAsync(localFilePath, supabasePath, options, onProgress);

#pragma warning disable RS0026 // the overloads differ in their first parameter
    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.update_file")]
    public Task<string> UpdateAsync(
        string localFilePath,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default
    )
    {
        options ??= new FileOptions();
        return this.UploadOrUpdate(localFilePath, supabasePath, options, onProgress, cancellationToken, HttpMethod.Put, options.ContentTypeFor(localFilePath));
    }

    /// <inheritdoc />
    [Obsolete("Favor UpdateAsync instead. This member will be removed in v9.")]
    public Task<string> Update(
        byte[] data,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null
    ) => this.UpdateAsync(data, supabasePath, options, onProgress);

    /// <inheritdoc />
    public Task<string> UpdateAsync(
        byte[] data,
        string supabasePath,
        FileOptions? options = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default
    )
    {
        options ??= new FileOptions();
        return this.UploadOrUpdate(data, supabasePath, options, onProgress, cancellationToken, HttpMethod.Put, options.ContentTypeFor(supabasePath));
    }
#pragma warning restore RS0026

    /// <inheritdoc />
    [Obsolete("Favor StartResumableUpload instead. This member will be removed in v9.")]
    [ImplementedCapability("storage.file_buckets.upload", "File-path and byte[] overloads; onProgress + FileOptions (content-type, cache-control, upsert).")]
    public Task UploadOrResume(
        string localPath,
        string fileName,
        FileOptions? options,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default
    )
    {
        options ??= new FileOptions();
        return this.UploadOrContinue(
            localPath,
            fileName,
            options,
            onProgress,
            cancellationToken
        );
    }

    /// <inheritdoc />
    [Obsolete("Favor StartResumableUpload instead. This member will be removed in v9.")]
    public Task UploadOrResume(
        byte[] data,
        string fileName,
        FileOptions? options,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default
    )
    {
        options ??= new FileOptions();
        return this.UploadOrContinue(data, fileName, options, onProgress, cancellationToken);
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.resumable_upload")]
    public IResumableUpload StartResumableUpload(ResumableUploadSource source, string supabasePath, FileOptions? options = null, ResumableUploadOptions? resumableOptions = null, CancellationToken cancellationToken = default) =>
        this.ResumableUploads().Start(source, this.ValidObjectPath(supabasePath), options, resumableOptions, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.resumable_upload")]
    public Task<IReadOnlyList<ResumableUploadRecord>> ListResumableUploadsAsync(CancellationToken cancellationToken = default) =>
        this.ResumableUploads().ListAsync(cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.resumable_upload")]
    public Task<IResumableUpload> ResumeResumableUploadAsync(string uploadId, ResumableUploadSource source, FileOptions? options = null, ResumableUploadOptions? resumableOptions = null, CancellationToken cancellationToken = default) =>
        this.ResumableUploads().ResumeAsync(uploadId, source, options, resumableOptions, cancellationToken);

    /// <inheritdoc />
    [Obsolete("Favor MoveAsync instead. This member will be removed in v9.")]
    public Task<bool> Move(
        string fromPath,
        string toPath,
        DestinationOptions? options = null
    ) => this.MoveAsync(fromPath, toPath, options);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.move")]
    [ImplementedCapability("storage.file_buckets.move_cross_bucket")]
    public async Task<bool> MoveAsync(
        string fromPath,
        string toPath,
        DestinationOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        var body = new Dictionary<string, string?>
        {
            { "bucketId", this.BucketId },
            { "sourceKey", fromPath },
            { "destinationKey", toPath },
            { "destinationBucket", options?.DestinationBucket },
        };
        if (options?.SourceVersionId != null)
            body.Add("sourceVersionId", options.SourceVersionId);

        await Helpers.MakeRequestAsync<GenericResponse>(
            this.requestClient,
            this.Options,
            HttpMethod.Post,
            $"{this.Url}/object/move",
            body,
            this.Headers,
            cancellationToken
        ).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc />
    [Obsolete("Favor CopyAsync instead. This member will be removed in v9.")]
    public Task<bool> Copy(
        string fromPath,
        string toPath,
        DestinationOptions? options = null
    ) => this.CopyAsync(fromPath, toPath, options);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.copy")]
    [ImplementedCapability("storage.file_buckets.copy_cross_bucket")]
    public async Task<bool> CopyAsync(
        string fromPath,
        string toPath,
        DestinationOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        var body = new Dictionary<string, string?>
        {
            { "bucketId", this.BucketId },
            { "sourceKey", fromPath },
            { "destinationKey", toPath },
            { "destinationBucket", options?.DestinationBucket },
        };
        if (options?.SourceVersionId != null)
            body.Add("sourceVersionId", options.SourceVersionId);

        await Helpers.MakeRequestAsync<GenericResponse>(
            this.requestClient,
            this.Options,
            HttpMethod.Post,
            $"{this.Url}/object/copy",
            body,
            this.Headers,
            cancellationToken
        ).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.download")]
    [ImplementedCapability("storage.file_buckets.download_with_transform", "Image transforms applied inline via the TransformOptions argument on Download/DownloadPublicFile.")]
    public Task<string> Download(
        string supabasePath,
        string localPath,
        TransformOptions? transformOptions = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null
    )
    {
        var url = this.DownloadUrl(supabasePath, transformOptions);
        return this.DownloadFile(url, localPath, transformOptions, onProgress, cancellationToken, cacheNonce);
    }

    /// <inheritdoc />
    public Task<string> Download(
        string supabasePath,
        string localPath,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null
    ) => this.Download(supabasePath, localPath, null, onProgress: onProgress, cancellationToken, cacheNonce);

    /// <inheritdoc />
    public Task<byte[]> Download(
        string supabasePath,
        TransformOptions? transformOptions = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null
    )
    {
        var url = this.DownloadUrl(supabasePath, transformOptions);
        return this.DownloadBytes(url, transformOptions, onProgress, cancellationToken, cacheNonce);
    }

    /// <inheritdoc />
    public Task<byte[]> Download(string supabasePath, EventHandler<float>? onProgress = null, CancellationToken cancellationToken = default, string? cacheNonce = null) =>
        this.Download(supabasePath, transformOptions: null, onProgress: onProgress, cancellationToken, cacheNonce);

    /// <inheritdoc />
    [Obsolete("Favor DownloadSpecificVersionAsync instead. This member will be removed in v9.")]
    [ImplementedCapability("storage.file_buckets.download_specific_version")]
    public Task<byte[]> DownloadVersionAsync(string supabasePath, string versionId, CancellationToken cancellationToken = default) =>
        this.DownloadSpecificVersionAsync(supabasePath, versionId, new DownloadRequestOptions(), cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.download_specific_version")]
    [ImplementedCapability("storage.file_buckets.transfer_progress")]
    public Task<byte[]> DownloadSpecificVersionAsync(string supabasePath, string versionId, DownloadRequestOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new DownloadRequestOptions();
        if (versionId is null)
            throw new ArgumentNullException(nameof(versionId));
        if (options.Transform is { IsEmpty: false })
            throw new ArgumentException("A specific version cannot be downloaded with an image transformation.", nameof(options));
        var url = $"{this.Url}/object/{this.EscapeForRequestUrl(supabasePath, nameof(supabasePath))}";
        return this.DownloadBytes(url, cancellationToken: cancellationToken, cacheNonce: options.CacheNonce, versionId: versionId, transferProgress: options.Progress);
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.download_as_stream")]
    [ImplementedCapability("storage.file_buckets.transfer_progress")]
    public async Task<FileDownload> DownloadStreamAsync(string supabasePath, DownloadRequestOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new DownloadRequestOptions();
        var uri = DownloadUri(this.DownloadUrl(supabasePath, options.Transform), options.Transform, options.CacheNonce);
        var headers = await Helpers.AuthorizeAsync(this.Options, this.Headers, cancellationToken).ConfigureAwait(false);
        var response = await this.downloadClient.OpenDownloadAsync(uri, headers, this.Options, cancellationToken).ConfigureAwait(false);
        // Stryker disable once Boolean : an earlier await left the caller's context
        return new FileDownload(response, await response.Content.ReadAsStreamAsync().ConfigureAwait(false), options.Progress);
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.transfer_progress")]
    public Task<byte[]> DownloadAsync(string supabasePath, DownloadRequestOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new DownloadRequestOptions();
        var url = this.DownloadUrl(supabasePath, options.Transform);
        return this.DownloadBytes(url, options.Transform, null, cancellationToken, options.CacheNonce, transferProgress: options.Progress);
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.transfer_progress")]
    public Task<string> DownloadToFileAsync(string supabasePath, string localPath, DownloadRequestOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new DownloadRequestOptions();
        var url = this.DownloadUrl(supabasePath, options.Transform);
        return this.DownloadFile(url, localPath, options.Transform, null, cancellationToken, options.CacheNonce, options.Progress);
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.transfer_progress")]
    public Task<byte[]> DownloadPublicAsync(string supabasePath, DownloadRequestOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new DownloadRequestOptions();
        var url = this.GetPublicUrl(supabasePath, options.Transform);
        return this.DownloadBytes(url, options.Transform, null, cancellationToken, options.CacheNonce, transferProgress: options.Progress);
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.transfer_progress")]
    public Task<string> DownloadPublicToFileAsync(string supabasePath, string localPath, DownloadRequestOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new DownloadRequestOptions();
        var url = this.GetPublicUrl(supabasePath, options.Transform);
        return this.DownloadFile(url, localPath, options.Transform, null, cancellationToken, options.CacheNonce, options.Progress);
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.download")]
    public Task<string> DownloadPublicFile(
        string supabasePath,
        string localPath,
        TransformOptions? transformOptions = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null
    )
    {
        var url = this.GetPublicUrl(supabasePath, transformOptions);
        return this.DownloadFile(url, localPath, transformOptions, onProgress, cancellationToken, cacheNonce);
    }

    /// <inheritdoc />
    public Task<byte[]> DownloadPublicFile(
        string supabasePath,
        TransformOptions? transformOptions = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null
    )
    {
        var url = this.GetPublicUrl(supabasePath, transformOptions);
        return this.DownloadBytes(url, transformOptions, onProgress, cancellationToken, cacheNonce);
    }

    /// <inheritdoc />
    [Obsolete("Favor RemoveAsync instead. This member will be removed in v9.")]
    public Task<FileObject?> Remove(string path) => this.RemoveAsync(path);

#pragma warning disable RS0026 // the overloads differ in their first parameter
    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.remove")]
    public async Task<FileObject?> RemoveAsync(string path, CancellationToken cancellationToken = default)
    {
        var result = await this.RemoveAsync([path], cancellationToken).ConfigureAwait(false);
        return result?.FirstOrDefault();
    }

    /// <inheritdoc />
    [Obsolete("Favor RemoveAsync instead. This member will be removed in v9.")]
    public Task<List<FileObject>?> Remove(List<string> paths) => this.RemoveAsync(paths);

    /// <inheritdoc />
    public async Task<List<FileObject>?> RemoveAsync(List<string> paths, CancellationToken cancellationToken = default)
    {
        var data = new Dictionary<string, object> { { "prefixes", paths } };
        var response = await Helpers.MakeRequestAsync<List<FileObject>>(
            this.requestClient,
            this.Options,
            HttpMethod.Delete,
            $"{this.Url}/object/{this.BucketId}",
            data,
            this.Headers,
            cancellationToken
        ).ConfigureAwait(false);

        return response;
    }
#pragma warning restore RS0026

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.remove_specific_version")]
    public async Task<FileObject?> RemoveVersionAsync(string path, string versionId, CancellationToken cancellationToken = default)
    {
        if (versionId is null)
            throw new ArgumentNullException(nameof(versionId));
        var prefix = new Dictionary<string, string> { { "path", path }, { "versionId", versionId } };
        var data = new Dictionary<string, object> { { "prefixes", new[] { prefix } } };
        var removed = await Helpers.MakeRequestAsync<List<FileObject>>(this.requestClient, this.Options, HttpMethod.Delete, $"{this.Url}/object/{this.BucketId}", data, this.Headers, cancellationToken).ConfigureAwait(false);
        return removed?.FirstOrDefault();
    }

    /// <inheritdoc />
    [Obsolete("Favor CreateUploadSignedUrlAsync instead. This member will be removed in v9.")]
    public Task<UploadSignedUrl> CreateUploadSignedUrl(string supabasePath) => this.CreateUploadSignedUrlAsync(supabasePath);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.create_signed_upload_url")]
    public async Task<UploadSignedUrl> CreateUploadSignedUrlAsync(string supabasePath, CancellationToken cancellationToken = default)
    {
        var url = $"{this.Url}/object/upload/sign/{this.EscapeForRequestUrl(supabasePath, nameof(supabasePath))}";
        var response = await Helpers.MakeRequestAsync<CreatedUploadSignedUrlResponse>(
            this.requestClient,
            this.Options,
            HttpMethod.Post,
            url,
            null,
            this.Headers,
            cancellationToken
        ).ConfigureAwait(false);

        if (
            response == null
            || string.IsNullOrEmpty(response.Url)
            || !response.Url!.Contains("token")
        )
            throw new SupabaseStorageException(
                "Response did not return with expected data. Does this token have proper permission to generate a url?"
            );

        var generatedUri = new Uri($"{this.Url}{response.Url}");
        var query = HttpUtility.ParseQueryString(generatedUri.Query);
        var token = query["token"];

        return new UploadSignedUrl(generatedUri, token, supabasePath);
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.purge_cache")]
    public Task<GenericResponse?> PurgeCache(
        string path,
        PurgeCacheOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        var url = options.ToPurgeUrl($"{this.Url}/cdn/{this.EscapeForRequestUrl(path, nameof(path))}");
        return Helpers.MakeRequestAsync<GenericResponse>(this.requestClient, this.Options, HttpMethod.Delete, url, null, this.Headers, cancellationToken);
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.file_exists")]
    public async Task<bool> ExistsAsync(string path, CancellationToken cancellationToken = default)
    {
        try
        {
            await this.InfoAsync(path, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (SupabaseStorageException ex) when (
            ex.Code == "NoSuchKey" || ((int?) ex.Response?.StatusCode == 404 && ex.Code == null))
        {
            return false;
        }
    }

    private async Task<string> UploadOrUpdate(
        string localPath,
        string supabasePath,
        FileOptions options,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        HttpMethod? method = null,
        string? contentType = null
    )
    {
        var uri = new Uri($"{this.Url}/object/{this.EscapeForRequestUrl(supabasePath, nameof(supabasePath))}");

        var headers = new Header();
        headers.Add(await Helpers.AuthorizeAsync(this.Options, this.UploadHeaders(), cancellationToken).ConfigureAwait(false));
        headers.Add("cache-control", $"max-age={options.CacheControl}");
        headers.Add("content-type", contentType ?? options.ContentType);

        if (options.Upsert)
            headers.Add("x-upsert", options.Upsert.ToString().ToLower());

        if (options.Metadata != null)
            headers.Add("x-metadata", ParseMetadata(options.Metadata));

        options.Headers?.ToList().ForEach(x => headers.Add(x.Key, x.Value));

        if (options.Duplex != null)
            headers.Add("x-duplex", options.Duplex.ToLower());

        var progress = new Progress<float>();

        if (onProgress != null)
            progress.ProgressChanged += onProgress;

        await this.uploadClient.UploadFileAsync(uri, localPath, headers.Get(), progress, cancellationToken, this.Options.TracePropagation, options.Progress, method).ConfigureAwait(false);

        return this.GetFinalPath(supabasePath);
    }

    private async Task UploadOrContinue(
        string localPath,
        string fileName,
        FileOptions options,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default
    )
    {
        var uri = new Uri($"{this.Url}/upload/resumable");

        var headers = new Header();
        headers.Add(await Helpers.AuthorizeAsync(this.Options, this.UploadHeaders(), cancellationToken).ConfigureAwait(false));
        headers.Add("cache-control", $"max-age={options.CacheControl}");

        var metadata = new MetadataCollection
        {
            ["bucketName"] = this.BucketId,
            ["objectName"] = fileName,
            ["contentType"] = options.ContentType,
            ["cacheControl"] = options.CacheControl,
        };

        if (options.Upsert)
            headers.Add("x-upsert", options.Upsert.ToString().ToLower());

        if (options.Metadata != null)
            metadata["metadata"] = JsonSerializer.Serialize(options.Metadata, Helpers.SerializerOptions);

        options.Headers?.ToList().ForEach(x => headers.Add(x.Key, x.Value));

        if (options.Duplex != null)
            headers.Add("x-duplex", options.Duplex.ToLower());

        var progress = new Progress<float>();

        if (onProgress != null)
            progress.ProgressChanged += onProgress;

        await this.uploadClient.UploadOrContinueFileAsync(
            uri,
            localPath,
            metadata,
            headers.Get(),
            progress,
            cancellationToken,
            this.Options.TracePropagation,
            options.Progress
        ).ConfigureAwait(false);
    }

    private async Task UploadOrContinue(
        byte[] data,
        string fileName,
        FileOptions options,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default
    )
    {
        var uri = new Uri($"{this.Url}/upload/resumable");

        var headers = new Header();
        headers.Add(await Helpers.AuthorizeAsync(this.Options, this.UploadHeaders(), cancellationToken).ConfigureAwait(false));
        headers.Add("cache-control", $"max-age={options.CacheControl}");

        var metadata = new MetadataCollection
        {
            ["bucketName"] = this.BucketId,
            ["objectName"] = fileName,
            ["contentType"] = options.ContentType,
            ["cacheControl"] = options.CacheControl,
        };

        if (options.Upsert)
            headers.Add("x-upsert", options.Upsert.ToString().ToLower());

        if (options.Metadata != null)
            metadata["metadata"] = JsonSerializer.Serialize(options.Metadata, Helpers.SerializerOptions);

        options.Headers?.ToList().ForEach(x => headers.Add(x.Key, x.Value));

        if (options.Duplex != null)
            headers.Add("x-duplex", options.Duplex.ToLower());

        var progress = new Progress<float>();

        if (onProgress != null)
            progress.ProgressChanged += onProgress;

        await this.uploadClient.UploadOrContinueByteAsync(
            uri,
            data,
            metadata,
            headers.Get(),
            progress,
            cancellationToken,
            this.Options.TracePropagation,
            options.Progress
        ).ConfigureAwait(false);
    }

    private static string ParseMetadata(Dictionary<string, string> metadata)
    {
        var json = JsonSerializer.Serialize(metadata, Helpers.SerializerOptions);
        var base64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json));

        return base64;
    }

    private async Task<string> UploadOrUpdate(
        byte[] data,
        string supabasePath,
        FileOptions options,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        HttpMethod? method = null,
        string? contentType = null
    )
    {
        var uri = new Uri($"{this.Url}/object/{this.EscapeForRequestUrl(supabasePath, nameof(supabasePath))}");

        var headers = new Header();
        headers.Add(await Helpers.AuthorizeAsync(this.Options, this.UploadHeaders(), cancellationToken).ConfigureAwait(false));
        headers.Add("cache-control", $"max-age={options.CacheControl}");
        headers.Add("content-type", contentType ?? options.ContentType);

        if (options.Upsert)
            headers.Add("x-upsert", options.Upsert.ToString().ToLower());

        if (options.Metadata != null)
            headers.Add("x-metadata", ParseMetadata(options.Metadata));

        options.Headers?.ToList().ForEach(x => headers.Add(x.Key, x.Value));

        if (options.Duplex != null)
            headers.Add("x-duplex", options.Duplex.ToLower());

        var progress = new Progress<float>();

        if (onProgress != null)
            progress.ProgressChanged += onProgress;

        await this.uploadClient.UploadBytesAsync(uri, data, headers.Get(), progress, cancellationToken, this.Options.TracePropagation, options.Progress, method).ConfigureAwait(false);

        return this.GetFinalPath(supabasePath);
    }

    private async Task<string> DownloadFile(
        string url,
        string localPath,
        TransformOptions? transformOptions = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null,
        IProgress<TransferProgress>? transferProgress = null
    )
    {
        var progress = new Progress<float>();

        if (onProgress != null)
            progress.ProgressChanged += onProgress;

        var stream = await this.downloadClient.DownloadDataAsync(
            DownloadUri(url, transformOptions, cacheNonce),
            this.Options,
            await Helpers.AuthorizeAsync(this.Options, this.Headers, cancellationToken).ConfigureAwait(false),
            progress,
            cancellationToken,
            transferProgress
        ).ConfigureAwait(false);

        using var fileStream = new FileStream(
            localPath,
            FileMode.Create,
            FileAccess.Write
        );

        stream.WriteTo(fileStream);

        return localPath;
    }

    private async Task<byte[]> DownloadBytes(
        string url,
        TransformOptions? transformOptions = null,
        EventHandler<float>? onProgress = null,
        CancellationToken cancellationToken = default,
        string? cacheNonce = null,
        string? versionId = null,
        IProgress<TransferProgress>? transferProgress = null
    )
    {
        var progress = new Progress<float>();

        if (onProgress != null)
            progress.ProgressChanged += onProgress;

        var stream = await this.downloadClient.DownloadDataAsync(
            DownloadUri(url, transformOptions, cacheNonce, versionId),
            this.Options,
            await Helpers.AuthorizeAsync(this.Options, this.Headers, cancellationToken).ConfigureAwait(false),
            progress,
            cancellationToken,
            transferProgress
        ).ConfigureAwait(false);

        return stream.ToArray();
    }

    private string DownloadUrl(string supabasePath, TransformOptions? transformOptions) =>
        transformOptions is { IsEmpty: false }
            ? $"{this.Url}/render/image/authenticated/{this.EscapeForRequestUrl(supabasePath, nameof(supabasePath))}"
            : $"{this.Url}/object/{this.EscapeForRequestUrl(supabasePath, nameof(supabasePath))}";

    private static Uri DownloadUri(string url, TransformOptions? transformOptions, string? cacheNonce = null, string? versionId = null)
    {
        var query = HttpUtility.ParseQueryString(string.Empty);
        var builder = new UriBuilder(url);

        if (transformOptions is { IsEmpty: false })
            query.Add(transformOptions.ToQueryCollection());

        if (cacheNonce != null)
            query.Add("cacheNonce", cacheNonce);

        if (versionId != null)
            query.Add("versionId", versionId);

        builder.Query = query.ToString();
        return builder.Uri;
    }

    private Dictionary<string, string> UploadHeaders()
    {
        lock (this.headersGate)
            return HeaderOverrides.CarriedBy(this.Headers).AppliedTo(this.StorageHeader.Get());
    }

    private ResumableUploadLauncher ResumableUploads() =>
        new(this.uploadClient, this.Options, () => this.UploadHeaders(), this.Url, this.BucketId!);

    private string ValidObjectPath(string supabasePath)
    {
        if (string.IsNullOrWhiteSpace(supabasePath))
            throw new ArgumentException("The object path is required.", nameof(supabasePath));

        this.EscapeForRequestUrl(supabasePath, nameof(supabasePath));
        return supabasePath;
    }

    private string GetFinalPath(string path) => $"{this.BucketId}/{path}";

    private string EscapeForRequestUrl(string key, string paramName) => PathSegment.EscapeObjectPath(this.GetFinalPath(key), paramName);
}

