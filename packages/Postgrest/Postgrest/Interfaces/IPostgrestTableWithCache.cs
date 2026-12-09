using System.Threading;
using System.Threading.Tasks;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Requests;

namespace Supabase.Postgrest.Interfaces
{
    /// <summary>
    /// A query builder whose reads return a <see cref="CacheBackedRequest{TModel}"/>: the last cached result first,
    /// then the result from the server.
    /// </summary>
    /// <typeparam name="T">The model the table's rows are read into.</typeparam>
    public interface IPostgrestTableWithCache<T> : IPostgrestTable<T> where T : BaseModel, new()
    {
        /// <summary>
        /// Reads the rows the query matches, through the cache. The returned request already holds the cached rows
        /// for this query in <see cref="CacheBackedRequest{TModel}.Models"/>, if any, and the request to the server
        /// runs in the background: when it completes, it caches the new rows, sets
        /// <see cref="CacheBackedRequest{TModel}.Response"/> and raises <see cref="CacheBackedRequest{TModel}.RemoteModelsPopulated"/>.
        /// A failure of the background request is not thrown.
        /// </summary>
        /// <param name="cancellationToken">Cancels the request to the server.</param>
        /// <returns>The request, holding the cached rows, if any.</returns>
        /// <example>
        /// <code><![CDATA[
        /// var request = await client.Table<Movie>(cacheProvider).Get();
        /// Render(request.Models);
        /// request.RemoteModelsPopulated += sender => Render(sender.Response!.Models);
        /// ]]></code>
        /// </example>
        public new Task<CacheBackedRequest<T>> Get(CancellationToken cancellationToken = default);
    }
}