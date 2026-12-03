using System.Collections.Specialized;

namespace Supabase.Postgrest.Common;

internal sealed record RowWindow
{
    internal static RowWindow Unbounded { get; } = new();

    internal int? Limit { get; init; }
    internal string? LimitForeignTable { get; init; }
    internal int? Offset { get; init; }
    internal string? OffsetForeignTable { get; init; }
    internal int? RangeFrom { get; init; }
    internal int? RangeTo { get; init; }

    internal RowWindow LimitedTo(int limit, string? foreignTable) =>
        this with { Limit = limit, LimitForeignTable = foreignTable };

    internal RowWindow StartingAfter(int offset, string? foreignTable) =>
        this with { Offset = offset, OffsetForeignTable = foreignTable };

    internal RowWindow RangeStartingAt(int from) => this with { RangeFrom = from };

    internal RowWindow RangeBetween(int from, int to) => this with { RangeFrom = from, RangeTo = to };

    internal void WriteTo(NameValueCollection query)
    {
        if (this.Limit is { } limit)
            query[KeyOf("limit", this.LimitForeignTable)] = limit.ToString();

        if (this.Offset is { } offset)
            query[KeyOf("offset", this.OffsetForeignTable)] = offset.ToString();
    }

    private static string KeyOf(string parameter, string? foreignTable) =>
        foreignTable != null ? $"{foreignTable}.{parameter}" : parameter;
}
