using System;
using Supabase.Postgrest.Common;

namespace Supabase.Postgrest.CallFunction;

internal sealed record FunctionName
{
    private readonly string value;

    private FunctionName(string value) => this.value = value;

    internal string Segment => PathSegment.Escape(this.value);

    internal string Value => this.value;

    internal static FunctionName Of(string? name) =>
        PathSegment.CanHold(name)
            ? new FunctionName(name!)
            : throw new ArgumentException("The function name must be a non-empty name, not '.' or '..'.", nameof(name));
}
