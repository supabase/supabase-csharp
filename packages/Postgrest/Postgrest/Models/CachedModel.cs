using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Supabase.Postgrest.Models;

/// <summary>
/// The rows of a read as an <see cref="Interfaces.IPostgrestCacheProvider"/> stores them, with the time they were cached.
/// </summary>
/// <typeparam name="TModel">The model the rows are read into.</typeparam>
public class CachedModel<TModel> where TModel : BaseModel, new()
{
    /// <summary>
    /// The cached rows.
    /// </summary>
    [JsonPropertyName("response")] public List<TModel>? Models { get; set; }

    /// <summary>
    /// When the rows were cached, in UTC.
    /// </summary>
    [JsonPropertyName("cachedAt")] public DateTime CachedAt { get; set; }
}
