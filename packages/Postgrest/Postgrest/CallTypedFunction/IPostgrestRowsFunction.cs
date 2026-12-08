using Supabase.Postgrest.Models;

namespace Supabase.Postgrest.CallTypedFunction;

/// <summary>
/// A call of a database function that returns rows of <typeparamref name="TModel"/>, which can be filtered, ordered
/// and paged before the request is sent. Called with <see cref="Interfaces.IPostgrestClient.CallFunction{TModel}(IPostgrestRowsFunction{TModel})"/>.
/// </summary>
/// <typeparam name="TModel">The model the returned rows are read into.</typeparam>
/// <remarks>
/// Implemented by code that supabase-typegen generates. A release may add members; regenerate after upgrading.
/// </remarks>
public interface IPostgrestRowsFunction<TModel> : IPostgrestFunction where TModel : BaseModel, new()
{
}
