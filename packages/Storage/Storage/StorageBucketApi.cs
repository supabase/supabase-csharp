using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core;
using Supabase.Core.Attributes;
using Supabase.Core.Extensions;
using Supabase.Storage.Common;
using Supabase.Storage.Exceptions;
using Supabase.Storage.Extensions;
using Supabase.Storage.FileBuckets.Common;
using Supabase.Storage.FileBuckets.GetBucketLifecycle;
using Supabase.Storage.FileBuckets.UpdateBucketLifecycle;
using Supabase.Storage.Interfaces;
using Supabase.Storage.SetHeader;

namespace Supabase.Storage;

/// <summary>
/// The bucket operations of Supabase Storage. <see cref="Client"/> builds on it and adds file, analytics and vector operations.
/// </summary>
public class StorageBucketApi : IStorageBucketApi<Bucket>
{
    /// <inheritdoc />
    public ClientOptions Options { get; protected set; }
    /// <summary>
    /// The base URL of the Storage service, such as <c>https://project.supabase.co/storage/v1</c>.
    /// </summary>
    protected string Url { get; set; }

    private protected readonly HttpClient requestClient;
    private protected readonly HttpClient uploadClient;
    private protected readonly HttpClient downloadClient;

    private readonly Dictionary<string, string> initializedHeaders;
    private readonly object headerOverridesGate = new();
    private HeaderOverrides headerOverrides = HeaderOverrides.None;
    private Dictionary<string, string> headers;
    /// <inheritdoc />
    public Dictionary<string, string> Headers
    {
        get
        {
            if (this.GetHeaders != null)
                this.headers = this.GetHeaders();

            return this.CurrentHeaderOverrides().AppliedTo(this.headers.MergeLeft(this.initializedHeaders));
        }
        set
        {
            this.headers = value;

            if (!this.headers.ContainsKey("X-Client-Info"))
                this.headers.Add("X-Client-Info", Util.GetAssemblyVersion(typeof(Client)));
        }
    }

    private protected void OverrideHeader(string name, string value)
    {
        lock (this.headerOverridesGate)
            this.headerOverrides = this.headerOverrides.With(name, value);
    }

    private HeaderOverrides CurrentHeaderOverrides()
    {
        lock (this.headerOverridesGate)
            return this.headerOverrides;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Headers passed to the constructor take precedence over the headers this function returns.
    /// </remarks>
    public Func<Dictionary<string, string>>? GetHeaders { get; set; }

    /// <summary>
    /// Creates the bucket operations of a Storage service.
    /// </summary>
    /// <param name="url">The base URL of the Storage service, such as <c>https://project.supabase.co/storage/v1</c>.</param>
    /// <param name="options">The client options. Null uses the defaults of <see cref="ClientOptions"/>.</param>
    /// <param name="headers">The headers to send with every request, such as <c>apikey</c> and <c>Authorization</c>.</param>
    // Resolves the HttpClients only after Options has settled to its final, caller-supplied value — a
    // previous version resolved these before a chained-from ctor's `this.Options = options` ran, so a
    // custom ClientOptions' timeouts/injected clients were silently ignored in favor of a throwaway
    // default ClientOptions().
    protected StorageBucketApi(string url, ClientOptions? options, Dictionary<string, string>? headers = null)
    {
        this.Url = url;
        this.Options = options ?? new ClientOptions();

        this.requestClient = Helpers.ResolveRequestClient(this.Options);
        this.uploadClient = Helpers.ResolveUploadClient(this.Options);
        this.downloadClient = Helpers.ResolveDownloadClient(this.Options);

        headers ??= new Dictionary<string, string>();
        this.headers = headers;
        this.initializedHeaders = headers;
    }

    /// <summary>
    /// Creates the bucket operations of a Storage service with the default <see cref="ClientOptions"/>.
    /// </summary>
    /// <param name="url">The base URL of the Storage service, such as <c>https://project.supabase.co/storage/v1</c>.</param>
    /// <param name="headers">The headers to send with every request, such as <c>apikey</c> and <c>Authorization</c>.</param>
    protected StorageBucketApi(string url, Dictionary<string, string>? headers = null)
        : this(url, (ClientOptions?) null, headers)
    { }

    /// <inheritdoc />
    [Obsolete("Favor ListBucketsAsync instead. This member will be removed in v9.")]
    public Task<List<Bucket>?> ListBuckets() => this.ListBucketsAsync();

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.list_file_buckets")]
    public Task<List<Bucket>?> ListBucketsAsync(CancellationToken cancellationToken = default) =>
        Helpers.MakeRequestAsync<List<Bucket>>(this.requestClient, this.Options, HttpMethod.Get, $"{this.Url}/bucket", null, this.Headers, cancellationToken);

    /// <inheritdoc />
    [Obsolete("Favor GetBucketAsync instead. This member will be removed in v9.")]
    public Task<Bucket?> GetBucket(string id) => this.GetBucketAsync(id);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.get_bucket")]
    public async Task<Bucket?> GetBucketAsync(string id, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await Helpers.MakeRequestAsync<Bucket>(this.requestClient, this.Options, HttpMethod.Get, $"{this.Url}/bucket/{id}", null, this.Headers, cancellationToken).ConfigureAwait(false);
            return result;
        }
        catch (SupabaseStorageException ex)
        {
            if (ex.Reason == FailureHint.Reason.NotFound)
                return null;
            else
                throw;
        }
    }

    /// <inheritdoc />
    [Obsolete("Favor CreateBucketAsync instead. This member will be removed in v9.")]
    public Task<string> CreateBucket(string id, BucketUpsertOptions? options = null) => this.CreateBucketAsync(id, options);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.create_file_bucket")]
    public async Task<string> CreateBucketAsync(string id, BucketUpsertOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new BucketUpsertOptions();

        var data = new BucketRequest
        {
            Id = id,
            Name = id,
            Public = options.Public,
            FileSizeLimit = options.FileSizeLimit,
            AllowedMimes = options.AllowedMimes,
            VersioningStatus = options.VersioningStatus
        };

        var result = await Helpers.MakeRequestAsync<Bucket>(this.requestClient, this.Options, HttpMethod.Post, $"{this.Url}/bucket", data, this.Headers, cancellationToken).ConfigureAwait(false);

        return result?.Name!;
    }

    /// <inheritdoc />
    [Obsolete("Favor UpdateBucketAsync instead. This member will be removed in v9.")]
    public Task<Bucket?> UpdateBucket(string id, BucketUpsertOptions? options = null) => this.UpdateBucketAsync(id, options);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.update_bucket")]
    public async Task<Bucket?> UpdateBucketAsync(string id, BucketUpsertOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new BucketUpsertOptions();

        var data = new BucketRequest
        {
            Id = id,
            Public = options.Public,
            FileSizeLimit = options.FileSizeLimit,
            AllowedMimes = options.AllowedMimes,
            VersioningStatus = options.VersioningStatus
        };

        var result = await Helpers.MakeRequestAsync<Bucket>(this.requestClient, this.Options, HttpMethod.Put, $"{this.Url}/bucket/{id}", data, this.Headers, cancellationToken).ConfigureAwait(false);

        return result;
    }

    /// <inheritdoc />
    [Obsolete("Favor EmptyBucketAsync instead. This member will be removed in v9.")]
    public Task<GenericResponse?> EmptyBucket(string id) => this.EmptyBucketAsync(id);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.empty_bucket")]
    public Task<GenericResponse?> EmptyBucketAsync(string id, CancellationToken cancellationToken = default) =>
        Helpers.MakeRequestAsync<GenericResponse>(this.requestClient, this.Options, HttpMethod.Post, $"{this.Url}/bucket/{id}/empty", null, this.Headers, cancellationToken);

    /// <inheritdoc />
    [Obsolete("Favor DeleteBucketAsync instead. This member will be removed in v9.")]
    public Task<GenericResponse?> DeleteBucket(string id) => this.DeleteBucketAsync(id);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.delete_file_bucket")]
    public Task<GenericResponse?> DeleteBucketAsync(string id, CancellationToken cancellationToken = default) =>
        Helpers.MakeRequestAsync<GenericResponse>(this.requestClient, this.Options, HttpMethod.Delete, $"{this.Url}/bucket/{id}", null, this.Headers, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.purge_bucket_cache")]
    public Task<GenericResponse?> PurgeBucketCache(
        string id,
        PurgeCacheOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        var url = options.ToPurgeUrl($"{this.Url}/cdn/{PathSegment.EscapeObjectPath(id, nameof(id))}");
        return Helpers.MakeRequestAsync<GenericResponse>(this.requestClient, this.Options, HttpMethod.Delete, url, null, this.Headers, cancellationToken);
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.purge_project_cache")]
    public Task PurgeProjectCacheAsync(PurgeCacheOptions? options = null, CancellationToken cancellationToken = default) =>
        Helpers.MakeRequestAsync(this.requestClient, this.Options, HttpMethod.Delete, options.ToPurgeUrl($"{this.Url}/cdn/"), null, this.Headers, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.delete_bucket_lifecycle")]
    public Task DeleteBucketLifecycleAsync(string id, CancellationToken cancellationToken = default) =>
        Helpers.MakeRequestAsync(this.requestClient, this.Options, HttpMethod.Delete, BucketLifecyclePath.For(this.Url, id), null, this.Headers, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.get_bucket_lifecycle")]
    public async Task<BucketLifecycle> GetBucketLifecycleAsync(string id, CancellationToken cancellationToken = default)
    {
        var response = await Helpers.MakeRequestAsync<GetBucketLifecycleResponse>(this.requestClient, this.Options, HttpMethod.Get, BucketLifecyclePath.For(this.Url, id), null, this.Headers, cancellationToken).ConfigureAwait(false)
            ?? throw new SupabaseStorageException("The storage service returned an empty lifecycle policy.");
        return response.ToLifecycle();
    }

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.update_bucket_lifecycle")]
    public async Task<BucketLifecycle> UpdateBucketLifecycleAsync(string id, BucketLifecycle lifecycle, CancellationToken cancellationToken = default)
    {
        if (lifecycle is null)
            throw new ArgumentNullException(nameof(lifecycle));
        var response = await Helpers.MakeRequestAsync<GetBucketLifecycleResponse>(this.requestClient, this.Options, HttpMethod.Put, BucketLifecyclePath.For(this.Url, id), new UpdateBucketLifecycleBody(lifecycle), this.Headers, cancellationToken).ConfigureAwait(false)
            ?? throw new SupabaseStorageException("The storage service returned an empty lifecycle policy.");
        return response.ToLifecycle();
    }
}
