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

namespace Supabase.Storage;

public class StorageBucketApi : IStorageBucketApi<Bucket>
{
    public ClientOptions Options { get; protected set; }
    protected string Url { get; set; }

    private protected readonly HttpClient requestClient;
    private protected readonly HttpClient uploadClient;
    private protected readonly HttpClient downloadClient;

    private readonly Dictionary<string, string> initializedHeaders;
    private Dictionary<string, string> headers;
    public Dictionary<string, string> Headers
    {
        get
        {
            if (this.GetHeaders != null)
                this.headers = this.GetHeaders();

            return this.headers.MergeLeft(this.initializedHeaders);
        }
        set
        {
            this.headers = value;

            if (!this.headers.ContainsKey("X-Client-Info"))
                this.headers.Add("X-Client-Info", Util.GetAssemblyVersion(typeof(Client)));
        }
    }

    /// <summary>
    /// Function that can be set to return dynamic headers.
    /// 
    /// Headers specified in the constructor will ALWAYS take precendece over headers returned by this function.
    /// </summary>
    public Func<Dictionary<string, string>>? GetHeaders { get; set; }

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

    protected StorageBucketApi(string url, Dictionary<string, string>? headers = null)
        : this(url, (ClientOptions?) null, headers)
    { }

    /// <summary>
    /// Retrieves the details of all Storage buckets within an existing product.
    /// </summary>
    /// <returns></returns>
    [Obsolete("Favor ListBucketsAsync instead. This member will be removed in v9.")]
    public Task<List<Bucket>?> ListBuckets() => this.ListBucketsAsync();

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.list_file_buckets")]
    public Task<List<Bucket>?> ListBucketsAsync(CancellationToken cancellationToken = default) =>
        Helpers.MakeRequestAsync<List<Bucket>>(this.requestClient, this.Options, HttpMethod.Get, $"{this.Url}/bucket", null, this.Headers, cancellationToken);

    /// <summary>
    /// Retrieves the details of an existing Storage bucket.
    /// </summary>
    /// <param name="id"></param>
    /// <returns></returns>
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

    /// <summary>
    /// Creates a new Storage bucket
    /// </summary>
    /// <param name="id"></param>
    /// <param name="options"></param>
    /// <returns>Bucket Id</returns>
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

    /// <summary>
    /// Updates a Storage bucket
    /// </summary>
    /// <param name="id"></param>
    /// <param name="options"></param>
    /// <returns></returns>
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

    /// <summary>
    /// Removes all objects inside a single bucket.
    /// </summary>
    /// <param name="id"></param>
    /// <returns></returns>
    [Obsolete("Favor EmptyBucketAsync instead. This member will be removed in v9.")]
    public Task<GenericResponse?> EmptyBucket(string id) => this.EmptyBucketAsync(id);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.empty_bucket")]
    public Task<GenericResponse?> EmptyBucketAsync(string id, CancellationToken cancellationToken = default) =>
        Helpers.MakeRequestAsync<GenericResponse>(this.requestClient, this.Options, HttpMethod.Post, $"{this.Url}/bucket/{id}/empty", null, this.Headers, cancellationToken);

    /// <summary>
    /// Deletes an existing bucket. A bucket can't be deleted with existing objects inside it.
    /// You must first <see cref="EmptyBucket(string)"/>
    /// </summary>
    /// <param name="id"></param>
    /// <returns></returns>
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
