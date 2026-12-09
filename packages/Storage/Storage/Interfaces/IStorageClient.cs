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
    /// Manages analytics (Apache Iceberg) buckets. Requires a service-role key.
    /// </summary>
    IStorageAnalyticsApi Analytics { get; }

    /// <summary>
    /// Operations on vector buckets.
    /// </summary>
    IStorageVectorBucketApi Vectors { get; }
}
