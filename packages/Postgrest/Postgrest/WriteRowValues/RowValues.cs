using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Supabase.Postgrest.Common;

namespace Supabase.Postgrest.WriteRowValues;

internal sealed class RowValues
{
    private RowValues(string json, IReadOnlyList<string> columns, bool holdsSeveralRows)
    {
        this.Json = json;
        this.Columns = columns;
        this.HoldsSeveralRows = holdsSeveralRows;
    }

    internal string Json { get; }

    internal IReadOnlyList<string> Columns { get; }

    internal bool HoldsSeveralRows { get; }

    internal static RowValues OfOneRow(IReadOnlyDictionary<string, object?> values, JsonSerializerOptions options) =>
        new(JsonSerializer.Serialize(values, options), Array.Empty<string>(), false);

    internal static RowValues OfRows(IReadOnlyList<IReadOnlyDictionary<string, object?>> rows, JsonSerializerOptions options) =>
        new(JsonSerializer.Serialize(rows, options), BulkColumns.UnionOf(rows.Select(row => row.Keys)), true);
}
