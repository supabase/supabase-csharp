using System.Collections.Generic;

namespace Supabase.Postgrest.CallTypedFunction;

/// <summary>
/// A call of a database function: the function, its schema and the arguments the call sets. Called with
/// <see cref="Interfaces.IPostgrestClient.ExecuteFunctionAsync"/> when its result is not read.
/// </summary>
/// <remarks>
/// Implemented by code that supabase-typegen generates. A release may add members; regenerate after upgrading.
/// </remarks>
public interface IPostgrestFunction
{
    /// <summary>
    /// The name of the function in the database.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// The schema of the function, or <c>null</c> for the schema of the client. A client returned by
    /// <see cref="Interfaces.IPostgrestClient.WithSchema"/> calls the function in its own schema.
    /// </summary>
    string? Schema { get; }

    /// <summary>
    /// The value of each argument the call sets, keyed by the name of the parameter. An argument left out takes the
    /// default the function declares.
    /// </summary>
    IReadOnlyDictionary<string, object?> Arguments { get; }
}
