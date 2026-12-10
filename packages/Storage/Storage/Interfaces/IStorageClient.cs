using Supabase.Core.Interfaces;
using Supabase.Storage.AnalyticsBuckets;
using Supabase.Storage.VectorBuckets;

namespace Supabase.Storage.Interfaces;

/// <summary>
/// The Supabase Storage client: the bucket operations, plus entry points to the files of a bucket, analytics buckets and vector buckets.
/// </summary>
/// <typeparam name="TBucket">The model returned for a bucket.</typeparam>
/// <typeparam name="TFileObject">The model returned for a file.</typeparam>
public interface IStorageClient<TBucket, TFileObject> : IStorageBucketApi<TBucket>, IGettableHeaders
    where TBucket : Bucket
    where TFileObject : FileObject
{
    /// <summary>
    /// Scopes the following file operations to one bucket. Nothing is sent to the service.
    /// </summary>
    /// <param name="id">The id of the bucket.</param>
    /// <returns>The file operations of that bucket.</returns>
    /// <example>
    /// <code><![CDATA[
    /// var avatars = storage.From("avatars");
    /// var files = await avatars.ListAsync();
    /// ]]></code>
    /// </example>
    IStorageFileApi<TFileObject> From(string id);

    /// <summary>
    /// Sets a header on every later request of this client. Nothing is sent to the service.
    /// </summary>
    /// <remarks>
    /// The header replaces any header of the same name, compared without regard to case, from the constructor,
    /// <see cref="Supabase.Core.Interfaces.IGettableHeaders.GetHeaders"/> or <see cref="IStorageBucketApi{TBucket}.Headers"/>.
    /// An <c>Authorization</c> header set here also wins over <see cref="ClientOptions.RetrieveAccessToken"/>.
    /// Headers that an operation sets for itself, and <see cref="FileOptions.Headers"/>, still win over it.
    /// Bucket, analytics and vector operations send it from now on, as do the file operations of buckets opened
    /// with <see cref="From"/> after this call. File operations opened before this call keep the headers they had.
    /// </remarks>
    /// <param name="name">The header name, such as <c>x-request-id</c>.</param>
    /// <param name="value">The header value. An empty value is sent as is.</param>
    /// <returns>This client, to chain further calls.</returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="name"/> or <paramref name="value"/> is null.</exception>
    /// <exception cref="System.ArgumentException"><paramref name="name"/> is empty or whitespace.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var storage = supabase.Storage.SetHeader("x-request-id", requestId);
    /// await storage.From("avatars").Upload(bytes, "user-1/avatar.png");
    /// ]]></code>
    /// </example>
    IStorageClient<TBucket, TFileObject> SetHeader(string name, string value);

    /// <summary>
    /// Manages analytics (Apache Iceberg) buckets. Requires a service-role key.
    /// </summary>
    IStorageAnalyticsApi Analytics { get; }

    /// <summary>
    /// Operations on vector buckets.
    /// </summary>
    IStorageVectorBucketApi Vectors { get; }
}
