using System.Collections.Generic;
using Supabase.Postgrest.CallTypedFunction;
using Supabase.Postgrest.Models;

namespace Postgrest.Tests.CallTypedFunction;

/// <summary>A function call that returns a value, written by hand the way a generator writes one.</summary>
internal sealed record ValueFunction<TResult>(string Name, IReadOnlyDictionary<string, object?> Arguments, string? Schema = null)
    : IPostgrestFunction<TResult>;

/// <summary>A function call that returns rows of a model, written by hand the way a generator writes one.</summary>
internal sealed record RowsFunction<TModel>(string Name, IReadOnlyDictionary<string, object?> Arguments, string? Schema = null)
    : IPostgrestRowsFunction<TModel> where TModel : BaseModel, new();

/// <summary>A function call whose result is not read, written by hand the way a generator writes one.</summary>
internal sealed record VoidFunction(string Name, IReadOnlyDictionary<string, object?> Arguments, string? Schema = null)
    : IPostgrestFunction;

/// <summary>The arguments of a call that sets none.</summary>
internal static class NoArguments
{
    internal static readonly IReadOnlyDictionary<string, object?> Value = new Dictionary<string, object?>();
}
