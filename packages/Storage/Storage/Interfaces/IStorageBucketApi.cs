using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Interfaces;
using Supabase.Storage.FileBuckets.Common;

namespace Supabase.Storage.Interfaces;

/// <summary>
/// The bucket operations of Supabase Storage: creating, listing, updating, emptying and deleting buckets, purging the CDN
/// cache and managing lifecycle policies.
/// </summary>
/// <typeparam name="TBucket">The model returned for a bucket.</typeparam>
public interface IStorageBucketApi<TBucket> : IGettableHeaders
    where TBucket : Bucket
{
    /// <summary>
    /// The options this client was created with.
    /// </summary>
    ClientOptions Options { get; }
    /// <summary>
    /// The headers sent with every request, including the ones <see cref="IGettableHeaders.GetHeaders"/> returns.
    /// </summary>
    Dictionary<string, string> Headers { get; set; }

    /// <summary>
    /// Creates a bucket. Favor <see cref="CreateBucketAsync"/>.
    /// </summary>
    /// <param name="id">The id of the bucket, also used as its name.</param>
    /// <param name="options">The visibility, file size limit, allowed MIME types and versioning status. Null creates a private bucket.</param>
    /// <returns>The name of the created bucket.</returns>
    [Obsolete("Favor CreateBucketAsync instead. This member will be removed in v9.")]
    Task<string> CreateBucket(string id, BucketUpsertOptions? options = null);
    /// <summary>
    /// Deletes an empty bucket. Favor <see cref="DeleteBucketAsync"/>.
    /// </summary>
    /// <param name="id">The id of the bucket.</param>
    /// <returns>The service acknowledgement.</returns>
    [Obsolete("Favor DeleteBucketAsync instead. This member will be removed in v9.")]
    Task<GenericResponse?> DeleteBucket(string id);
    /// <summary>
    /// Removes every object of a bucket. Favor <see cref="EmptyBucketAsync"/>.
    /// </summary>
    /// <param name="id">The id of the bucket.</param>
    /// <returns>The service acknowledgement.</returns>
    [Obsolete("Favor EmptyBucketAsync instead. This member will be removed in v9.")]
    Task<GenericResponse?> EmptyBucket(string id);
    /// <summary>
    /// Retrieves a bucket. Favor <see cref="GetBucketAsync"/>.
    /// </summary>
    /// <param name="id">The id of the bucket.</param>
    /// <returns>The bucket, or null when it does not exist.</returns>
    [Obsolete("Favor GetBucketAsync instead. This member will be removed in v9.")]
    Task<TBucket?> GetBucket(string id);
    /// <summary>
    /// Lists the buckets of the project. Favor <see cref="ListBucketsAsync"/>.
    /// </summary>
    /// <returns>The buckets, or null when the service returns no body.</returns>
    [Obsolete("Favor ListBucketsAsync instead. This member will be removed in v9.")]
    Task<List<TBucket>?> ListBuckets();
    /// <summary>
    /// Updates a bucket. Favor <see cref="UpdateBucketAsync"/>.
    /// </summary>
    /// <param name="id">The id of the bucket.</param>
    /// <param name="options">The visibility, file size limit, allowed MIME types and versioning status to set.</param>
    /// <returns>The service acknowledgement, read as a bucket.</returns>
    [Obsolete("Favor UpdateBucketAsync instead. This member will be removed in v9.")]
    Task<TBucket?> UpdateBucket(string id, BucketUpsertOptions? options = null);

    /// <summary>
    /// Creates a bucket.
    /// </summary>
    /// <param name="id">The id of the bucket, also used as its name. The service validates it.</param>
    /// <param name="options">The visibility, file size limit, allowed MIME types and versioning status. Null creates a private bucket.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The name of the created bucket.</returns>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request, for example because the bucket already exists.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await storage.CreateBucketAsync("avatars", new BucketUpsertOptions { Public = true });
    /// ]]></code>
    /// </example>
    Task<string> CreateBucketAsync(string id, BucketUpsertOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes an empty bucket. Empty it first with <see cref="EmptyBucketAsync"/>.
    /// </summary>
    /// <param name="id">The id of the bucket.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The service acknowledgement.</returns>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request, for example because the bucket is not empty or does not exist.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await storage.EmptyBucketAsync("avatars");
    /// await storage.DeleteBucketAsync("avatars");
    /// ]]></code>
    /// </example>
    Task<GenericResponse?> DeleteBucketAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes every object of a bucket.
    /// </summary>
    /// <param name="id">The id of the bucket.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The service acknowledgement.</returns>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request, for example because the bucket does not exist.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await storage.EmptyBucketAsync("avatars");
    /// ]]></code>
    /// </example>
    Task<GenericResponse?> EmptyBucketAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a bucket, or null when it does not exist.
    /// </summary>
    /// <param name="id">The id of the bucket.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The bucket, or null when it does not exist.</returns>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request for a reason other than a missing bucket.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var bucket = await storage.GetBucketAsync("avatars");
    /// ]]></code>
    /// </example>
    Task<TBucket?> GetBucketAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the buckets of the project.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The buckets, or null when the service returns no body.</returns>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var buckets = await storage.ListBucketsAsync();
    /// ]]></code>
    /// </example>
    Task<List<TBucket>?> ListBucketsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates a bucket.
    /// </summary>
    /// <param name="id">The id of the bucket.</param>
    /// <param name="options">The visibility, file size limit, allowed MIME types and versioning status to set. Null sends the defaults of <see cref="BucketUpsertOptions"/>, which make the bucket private.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The service acknowledgement, read as a bucket. Call <see cref="GetBucketAsync"/> for the updated bucket.</returns>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request, for example because the bucket does not exist.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await storage.UpdateBucketAsync("avatars", new BucketUpsertOptions { Public = false, FileSizeLimit = "5mb" });
    /// ]]></code>
    /// </example>
    Task<TBucket?> UpdateBucketAsync(string id, BucketUpsertOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Purges the CDN cache for every object in a bucket. Requires a service-role key.
    /// </summary>
    /// <param name="id">The bucket whose cached objects should be purged.</param>
    /// <param name="options">
    /// When <see cref="PurgeCacheOptions.Transformations"/> is <c>true</c>, only the transformed
    /// variants are purged; otherwise every cached version is purged.
    /// </param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The service acknowledgement of the purge.</returns>
    /// <exception cref="ArgumentException"><paramref name="id"/> leaves the bucket through a relative path segment such as <c>..</c>.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await storage.PurgeBucketCache("avatars", new PurgeCacheOptions { Transformations = true });
    /// ]]></code>
    /// </example>
    Task<GenericResponse?> PurgeBucketCache(string id, PurgeCacheOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Purges the CDN cache for every object in every bucket of the project. Requires a service-role key.
    /// </summary>
    /// <param name="options">
    /// When <see cref="PurgeCacheOptions.Transformations"/> is <c>true</c>, only the transformed
    /// variants are purged; otherwise every cached version is purged.
    /// </param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await storage.PurgeProjectCacheAsync();
    /// ]]></code>
    /// </example>
    Task PurgeProjectCacheAsync(PurgeCacheOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the lifecycle policy from a bucket. Succeeds even when no policy is stored.
    /// </summary>
    /// <param name="id">The id of the bucket.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <exception cref="ArgumentException"><paramref name="id"/> is null, empty, whitespace or a relative path segment.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request, for example because the bucket does not exist.</exception>
    /// <example>
    /// <code><![CDATA[
    /// await storage.DeleteBucketLifecycleAsync("avatars");
    /// ]]></code>
    /// </example>
    Task DeleteBucketLifecycleAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the lifecycle policy stored on a bucket. Throws when no policy is stored.
    /// </summary>
    /// <param name="id">The id of the bucket.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The lifecycle policy of the bucket.</returns>
    /// <exception cref="ArgumentException"><paramref name="id"/> is null, empty, whitespace or a relative path segment.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request, for example because the bucket has no lifecycle policy, or returned no policy.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var lifecycle = await storage.GetBucketLifecycleAsync("avatars");
    /// ]]></code>
    /// </example>
    Task<BucketLifecycle> GetBucketLifecycleAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the lifecycle policy of a bucket and returns it as stored, with the rule ids the service generated.
    /// </summary>
    /// <param name="id">The id of the bucket.</param>
    /// <param name="lifecycle">The policy to store. The service validates its rules.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The lifecycle policy as the service stored it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="lifecycle"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="id"/> is null, empty, whitespace or a relative path segment.</exception>
    /// <exception cref="Exceptions.SupabaseStorageException">The service rejected the request, for example because a rule is not valid, or returned no policy.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var stored = await storage.UpdateBucketLifecycleAsync("avatars", new BucketLifecycle
    /// {
    ///     Rules = new[]
    ///     {
    ///         new LifecycleRule
    ///         {
    ///             Status = LifecycleRuleStatus.Enabled,
    ///             NoncurrentVersionExpiration = new NoncurrentVersionExpiration { NoncurrentDays = 30 },
    ///         },
    ///     },
    /// });
    /// ]]></code>
    /// </example>
    Task<BucketLifecycle> UpdateBucketLifecycleAsync(string id, BucketLifecycle lifecycle, CancellationToken cancellationToken = default);
}