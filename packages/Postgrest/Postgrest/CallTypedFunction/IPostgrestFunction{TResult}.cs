namespace Supabase.Postgrest.CallTypedFunction;

/// <summary>
/// A call of a database function that returns a value, a set of values, or anything else read as
/// <typeparamref name="TResult"/>. Called with <see cref="Interfaces.IPostgrestClient.CallFunctionAsync{TResult}"/>.
/// </summary>
/// <typeparam name="TResult">The type the result of the function is read as.</typeparam>
/// <remarks>
/// Implemented by code that supabase-typegen generates. A release may add members; regenerate after upgrading.
/// </remarks>
public interface IPostgrestFunction<TResult> : IPostgrestFunction
{
}
