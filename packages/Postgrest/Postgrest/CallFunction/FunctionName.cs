using System;

namespace Supabase.Postgrest.CallFunction;

internal sealed record FunctionName
{
    private readonly string value;

    private FunctionName(string value) => this.value = value;

    internal string Segment => Uri.EscapeDataString(this.value);

    internal string Value => this.value;

    internal static FunctionName Of(string? name) =>
        IsSingleSegment(name)
            ? new FunctionName(name!)
            : throw new ArgumentException("The function name must be a non-empty name, not '.' or '..'.", nameof(name));

    private static bool IsSingleSegment(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name != "." && name != "..";
}
