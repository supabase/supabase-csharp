using System.Collections.Generic;
using Supabase.Postgrest.Models;

namespace Supabase.Postgrest.WriteRowValues;

/// <summary>
/// The changes to make to the rows of the table of <typeparamref name="TModel"/> a query filters: only the columns
/// they set are sent. A column they leave out keeps its value, and a column set to <c>null</c> is written as SQL
/// <c>NULL</c>. An update that sets no column changes nothing; with <see cref="QueryOptions.ReturnType.Representation"/>
/// PostgREST then answers with no rows whether or not the filter matched, so the response cannot tell the two apart.
/// Check that <see cref="Values"/> is empty before calling when that matters.
/// </summary>
/// <typeparam name="TModel">The model of the table the rows belong to.</typeparam>
/// <remarks>
/// Implemented by code that supabase-typegen generates. A release may add members; regenerate after upgrading.
/// </remarks>
public interface IPostgrestUpdate<TModel> where TModel : BaseModel, new()
{
    /// <summary>
    /// The new value of each column the update sets, keyed by the column's name in the database.
    /// </summary>
    IReadOnlyDictionary<string, object?> Values { get; }
}
