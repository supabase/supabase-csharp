using System.Collections.Generic;
using System.Linq;
using Supabase.Core.Attributes;
using Supabase.Postgrest.Extensions;

namespace Supabase.Postgrest.Common;

internal static class OrderParameter
{
    internal static string From(IEnumerable<QueryOrderer> orderers) =>
        string.Join(",", orderers.Select(ValueOf).Where(value => value != null));

    private static string? ValueOf(QueryOrderer orderer)
    {
        var nullPosition = orderer.NullPosition.GetAttribute<MapToAttribute>();
        var ordering = orderer.Ordering.GetAttribute<MapToAttribute>();

        return nullPosition == null || ordering == null
            ? null
            : $"{SelectorOf(orderer)}.{ordering.Mapping}.{nullPosition.Mapping}";
    }

    private static string SelectorOf(QueryOrderer orderer) =>
        string.IsNullOrEmpty(orderer.ForeignTable) ? orderer.Column : $"{orderer.ForeignTable}({orderer.Column})";
}
