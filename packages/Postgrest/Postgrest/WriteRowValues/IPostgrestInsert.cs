using System.Collections.Generic;
using Supabase.Postgrest.Models;

namespace Supabase.Postgrest.WriteRowValues;

/// <summary>
/// The values of a row to insert into the table of <typeparamref name="TModel"/>: only the columns they set are
/// sent. A column they leave out takes its database default, and a column set to <c>null</c> is written as SQL
/// <c>NULL</c>. Types generated from the database schema implement it; a caller can too, with any dictionary.
/// </summary>
/// <typeparam name="TModel">The model of the table the row goes to.</typeparam>
/// <remarks>
/// Implemented by code that supabase-typegen generates. A release may add members; regenerate after upgrading.
/// </remarks>
public interface IPostgrestInsert<TModel> where TModel : BaseModel, new()
{
    /// <summary>
    /// The value of each column the row sets, keyed by the column's name in the database.
    /// </summary>
    IReadOnlyDictionary<string, object?> Values { get; }
}
