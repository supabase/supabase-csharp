using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Postgrest.Caching;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Requests;
using Supabase.Postgrest.Responses;

namespace Supabase.Postgrest;

/// <summary>
/// A query builder whose reads return a <see cref="CacheBackedRequest{TModel}"/>: the last cached result first,
/// then the result from the server.
/// </summary>
/// <typeparam name="T">The model the table's rows are read into.</typeparam>
public class TableWithCache<T> : Table<T>, IPostgrestTableWithCache<T> where T : BaseModel, new()
{
    /// <summary>
    /// Represents a caching provider to be used with Get Requests.
    /// </summary>
    protected IPostgrestCacheProvider CacheProvider { get; }

    /// <summary>
    /// Creates a cached query builder for the table <typeparamref name="T"/> maps. Usually obtained from
    /// <see cref="IPostgrestClient.Table{T}(IPostgrestCacheProvider)"/> instead, which passes the client's settings.
    /// </summary>
    /// <param name="baseUrl">The PostgREST API URL, such as <c>http://localhost:3000</c>, without a trailing slash.</param>
    /// <param name="cacheProvider">Stores the results of reads.</param>
    /// <param name="serializerSettings">The JSON options used to read and write rows.</param>
    /// <param name="options">Optional client configuration.</param>
    public TableWithCache(string baseUrl, IPostgrestCacheProvider cacheProvider,
        JsonSerializerOptions serializerSettings, ClientOptions? options = null)
        : base(baseUrl, serializerSettings, options) => this.CacheProvider = cacheProvider;

    /// <inheritdoc />
    public new async Task<CacheBackedRequest<T>> Get(CancellationToken cancellationToken = default)
    {
        var action = new Func<Task<ModeledResponse<T>>>(() => base.Get(cancellationToken));
        var cacheModel = new CacheBackedRequest<T>(this, new SchemaScopedCache(this.CacheProvider, this.Schema), action);
        await cacheModel.TryLoadFromCacheAsync().ConfigureAwait(false);
        _ = cacheModel.InvokeAsync();
        return cacheModel;
    }
}
