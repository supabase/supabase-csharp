using System;
using System.Collections.Generic;
using Supabase.Postgrest.CallFunction;

namespace Supabase.Postgrest.CallTypedFunction;

internal sealed record TypedFunction(FunctionName Name, string? Schema, IReadOnlyDictionary<string, object?> Arguments)
{
    internal static TypedFunction Of(IPostgrestFunction? function)
    {
        var called = function ?? throw new ArgumentNullException(nameof(function));
        return new TypedFunction(FunctionName.Of(called.Name), called.Schema,
            called.Arguments ?? throw new ArgumentNullException(nameof(function)));
    }

    internal ClientOptions OptionsFrom(ClientOptions client) => client.ForTableIn(this.Schema);
}
