using System.Collections.Generic;
using Supabase.Core.Attributes;
using Supabase.Storage.AnalyticsBuckets;
using Supabase.Storage.Interfaces;
using Supabase.Storage.VectorBuckets;

namespace Supabase.Storage;

/// <summary>
/// The Supabase Storage client: bucket operations, and file, analytics and vector operations scoped to a bucket.
/// </summary>
/// <example>
/// <code><![CDATA[
/// var storage = new Client("https://project.supabase.co/storage/v1", new Dictionary<string, string>
/// {
///     ["apikey"] = supabaseKey,
///     ["Authorization"] = $"Bearer {supabaseKey}",
/// });
/// var buckets = await storage.ListBucketsAsync();
/// ]]></code>
/// </example>
public class Client : StorageBucketApi, IStorageClient<Bucket, FileObject>
{
    /// <summary>
    /// Creates a Storage client with the default <see cref="ClientOptions"/>.
    /// </summary>
    /// <param name="url">The base URL of the Storage service, such as <c>https://project.supabase.co/storage/v1</c>.</param>
    /// <param name="headers">The headers to send with every request, such as <c>apikey</c> and <c>Authorization</c>.</param>
    public Client(string url, Dictionary<string, string>? headers = null) : base(url, headers)
    { }

    /// <summary>
    /// Creates a Storage client.
    /// </summary>
    /// <param name="url">The base URL of the Storage service, such as <c>https://project.supabase.co/storage/v1</c>.</param>
    /// <param name="options">The client options. Null uses the defaults of <see cref="ClientOptions"/>.</param>
    /// <param name="headers">The headers to send with every request, such as <c>apikey</c> and <c>Authorization</c>.</param>
    public Client(string url, ClientOptions? options, Dictionary<string, string>? headers = null) : base(url, options, headers)
    { }

    /// <inheritdoc />
    public IStorageAnalyticsApi Analytics =>
        new StorageAnalyticsApi(this.Url, this.Options, this.requestClient, () => this.Headers);

    /// <inheritdoc />
    [ImplementedCapability("storage.file_buckets.access_bucket")]
    public IStorageFileApi<FileObject> From(string id) =>
        new StorageFileApi(this.Url, id, this.Options, this.Headers, this.requestClient, this.uploadClient, this.downloadClient);

    /// <inheritdoc />
    public IStorageClient<Bucket, FileObject> SetHeader(string name, string value)
    {
        this.OverrideHeader(name, value);
        return this;
    }

    /// <inheritdoc />
    public IStorageVectorBucketApi Vectors =>
        new StorageVectorBucketApi(this.Url, this.Options, this.requestClient, () => this.Headers);
}
