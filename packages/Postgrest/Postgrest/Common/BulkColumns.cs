using System.Collections.Generic;
using System.Linq;

namespace Supabase.Postgrest.Common;

internal static class BulkColumns
{
    internal static IReadOnlyList<string> UnionOf(object? requestBody) =>
        UnionOf(RowsOf(requestBody).OfType<IDictionary<string, object?>>().Select(row => row.Keys));

    internal static IReadOnlyList<string> UnionOf(IEnumerable<IEnumerable<string>> columnsOfEachRow) =>
        columnsOfEachRow
            .SelectMany(columns => columns)
            .Distinct()
            .Select(Quote)
            .ToList();

    private static IEnumerable<object> RowsOf(object? requestBody) =>
        requestBody as List<object> ?? Enumerable.Empty<object>();

    private static string Quote(string column) => $"\"{column}\"";
}
