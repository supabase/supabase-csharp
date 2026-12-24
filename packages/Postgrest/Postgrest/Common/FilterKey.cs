using System.Linq;

namespace Supabase.Postgrest.Common;

/// <summary>
/// The query key of a filter on a column. PostgREST reads some keys as options of the request, such as <c>limit</c>, and
/// drops a filter sent under one of them without an error. A column with such a name is double-quoted
/// (<c>"limit"=eq.100</c>), which PostgREST always reads as a column.
/// </summary>
internal static class FilterKey
{
    private static readonly string[] Options = { "select", "columns", "on_conflict" };

    // Also options after the path of an embedded table, as in `plans.limit`.
    private static readonly string[] EmbeddableOptions = { "order", "limit", "offset", "and", "or" };

    internal static string Of(string column)
    {
        var name = column.Substring(column.LastIndexOf('.') + 1);
        return Options.Contains(column) || EmbeddableOptions.Contains(name)
            ? $"{column.Substring(0, column.Length - name.Length)}\"{name}\""
            : column;
    }
}
