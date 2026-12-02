using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Supabase.Postgrest.Interfaces;

namespace Supabase.Postgrest.Caching;

internal sealed class SchemaScopedCache : IPostgrestCacheProvider
{
    private readonly IPostgrestCacheProvider cache;
    private readonly string schema;

    internal SchemaScopedCache(IPostgrestCacheProvider cache, string schema)
    {
        this.cache = cache;
        this.schema = schema;
    }

    public Task<T?> GetItem<T>(string key) => this.cache.GetItem<T>(this.Scoped(key));

    public Task SetItem(string key, object value) => this.cache.SetItem(this.Scoped(key), value);

    [ExcludeFromCodeCoverage]
    public Task ClearItem(string key) => this.cache.ClearItem(this.Scoped(key));

    [ExcludeFromCodeCoverage]
    public Task Empty() => this.cache.Empty();

    private string Scoped(string key) => $"{this.schema}:{key}";
}
