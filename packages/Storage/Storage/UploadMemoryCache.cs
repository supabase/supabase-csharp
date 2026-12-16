using System;
using System.Collections.Concurrent;
using System.Threading;

namespace Supabase.Storage;

/// <summary>
/// Provides thread-safe in-memory caching for resumable upload URLs with sliding expiration.
/// </summary>
public class UploadMemoryCache
{
    private static readonly ConcurrentDictionary<string, CacheEntry> Cache = new();

    private static TimeSpan defaultTtl = TimeSpan.FromMinutes(60);

    private static long version;

    private sealed class CacheEntry
    {
        public string Url { get; }
        public DateTimeOffset Expiration { get; private set; }
        public TimeSpan Ttl { get; }

        public CacheEntry(string url, TimeSpan ttl)
        {
            this.Url = url;
            this.Ttl = ttl <= TimeSpan.Zero ? TimeSpan.FromMinutes(5) : ttl;
            this.Touch();
        }

        public void Touch() => this.Expiration = DateTimeOffset.UtcNow.Add(this.Ttl);

        public bool IsExpired() => DateTimeOffset.UtcNow >= this.Expiration;
    }

    /// <summary>
    /// Sets the default time-to-live duration for future cache entries.
    /// </summary>
    /// <param name="ttl">The time-to-live duration. If less than or equal to zero, defaults to 5 minutes.</param>
    public static void SetDefaultTtl(TimeSpan ttl) => defaultTtl = ttl <= TimeSpan.Zero ? TimeSpan.FromMinutes(5) : ttl;

    /// <summary>
    /// Stores or updates a resumable upload URL in the cache for the specified key.
    /// </summary>
    /// <param name="key">The unique identifier for the cached URL.</param>
    /// <param name="url">The resumable upload URL to cache.</param>
    /// <param name="ttl">Optional time-to-live duration. If not specified, uses the default TTL.</param>
    /// <exception cref="ArgumentException">Thrown when key or url is null, empty, or whitespace.</exception>
    public static void Set(string key, string url, TimeSpan? ttl = null)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Key must be provided.", nameof(key));
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("Url must be provided.", nameof(url));

        var entryTtl = ttl.GetValueOrDefault(defaultTtl);
        Cache.AddOrUpdate(
            key,
            _ => new CacheEntry(url, entryTtl),
            (_, existing) => new CacheEntry(url, entryTtl)
        );

        Interlocked.Increment(ref version);
        CleanupIfNeeded();
    }

    /// <summary>
    /// Attempts to retrieve a cached URL by its key. Updates the sliding expiration on successful retrieval.
    /// </summary>
    /// <param name="key">The unique identifier for the cached URL.</param>
    /// <param name="url">When this method returns, contains the cached URL if found; otherwise, null.</param>
    /// <returns>True if the URL was found in the cache; otherwise, false.</returns>
    public static bool TryGet(string key, out string? url)
    {
        url = null;
        if (string.IsNullOrWhiteSpace(key))
            return false;

        if (!Cache.TryGetValue(key, out var entry)) return false;
        if (entry.IsExpired())
        {
            Cache.TryRemove(key, out _);
            return false;
        }

        entry.Touch();
        url = entry.Url;
        return true;

    }

    /// <summary>
    /// Removes a cached URL by its key.
    /// </summary>
    /// <param name="key">The unique identifier for the cached URL to remove.</param>
    /// <returns>True if the URL was successfully removed; otherwise, false.</returns>
    public static bool Remove(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return false;

        var removed = Cache.TryRemove(key, out _);
        if (removed)
            Interlocked.Increment(ref version);
        return removed;
    }

    /// <summary>
    /// Removes all cached URLs from the cache.
    /// </summary>
    public static void Clear()
    {
        Cache.Clear();
        Interlocked.Increment(ref version);
    }

    /// <summary>
    /// Gets the current number of entries in the cache.
    /// </summary>
    public static int Count => Cache.Count;

    private static void CleanupIfNeeded()
    {
        foreach (var kvp in Cache)
        {
            if (kvp.Value.IsExpired())
            {
                Cache.TryRemove(kvp.Key, out _);
            }
        }
    }
}