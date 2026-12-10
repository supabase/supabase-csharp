using System;

namespace Supabase.Postgrest.Common;

internal static class PathSegment
{
    internal static bool CanHold(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name != "." && name != "..";

    internal static string Escape(string name) => Uri.EscapeDataString(name);
}
