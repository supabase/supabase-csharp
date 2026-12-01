using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Text.RegularExpressions;
using Supabase.Postgrest.Interfaces;

namespace Supabase.Postgrest.Common;

internal sealed class PendingQuery
{
    internal List<IPostgrestQueryFilter> Filters { get; } = new();
    internal List<QueryOrderer> Orderers { get; } = new();
    internal List<RelatedRows> Embeds { get; } = new();
    internal string? ColumnQuery { get; set; }
    internal RowWindow Window { get; set; } = RowWindow.Unbounded;
    internal RowRepresentation Representation { get; set; } = RowRepresentation.Default;

    internal void WriteConstraintsTo(NameValueCollection query)
    {
        foreach (var parameter in this.Filters.Select(FilterParameter.From))
            query.Add(parameter.Key, parameter.Value);

        if (this.Orderers.Count > 0)
            query.Add("order", OrderParameter.From(this.Orderers));

        if (!string.IsNullOrEmpty(this.ColumnQuery) || this.Embeds.Count > 0)
            query["select"] = this.Selection();
    }

    private string Selection() =>
        string.Join(",", this.Columns().Concat(this.Embeds.Select(embed => embed.Render())));

    private IEnumerable<string> Columns() =>
        string.IsNullOrEmpty(this.ColumnQuery) ? new[] { "*" } : new[] { Regex.Replace(this.ColumnQuery!, @"\s", "") };

    internal void Clear()
    {
        this.ColumnQuery = null;
        this.Embeds.Clear();
        this.Filters.Clear();
        this.Orderers.Clear();
        this.Window = RowWindow.Unbounded;
        this.Representation = RowRepresentation.Default;
    }
}
