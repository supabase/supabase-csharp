using System.Threading.Tasks;

namespace Supabase.Postgrest.Interfaces
{
    /// <summary>
    /// Stores the results of reads for <see cref="IPostgrestTableWithCache{T}"/>, such as in memory, on disk or in
    /// local storage. Implemented by the caller.
    /// </summary>
    public interface IPostgrestCacheProvider
    {
        /// <summary>
        /// Returns the item stored under <paramref name="key"/>, read back as <typeparamref name="T"/>, usually by
        /// deserializing JSON.
        /// </summary>
        /// <param name="key">A reproducible key for a defined query.</param>
        /// <typeparam name="T">The type of the stored item, a <see cref="Models.CachedModel{TModel}"/>.</typeparam>
        /// <returns>The item, or null when nothing is stored under the key.</returns>
        public Task<T?> GetItem<T>(string key);

        /// <summary>
        /// Stores an item under <paramref name="key"/>, in a form <see cref="GetItem{T}"/> can read back, usually by
        /// serializing it to JSON.
        /// </summary>
        /// <param name="key">A reproducible key for a defined query.</param>
        /// <param name="value">An object of serializable data.</param>
        /// <returns>A task that completes when the item is stored.</returns>
        public Task SetItem(string key, object value);

        /// <summary>
        /// Removes the item stored under <paramref name="key"/>.
        /// </summary>
        /// <param name="key">A reproducible key for a defined query.</param>
        /// <returns>A task that completes when the item is removed.</returns>
        public Task ClearItem(string key);

        /// <summary>
        /// Removes every stored item.
        /// </summary>
        /// <returns>A task that completes when the cache is empty.</returns>
        public Task Empty();
    }
}