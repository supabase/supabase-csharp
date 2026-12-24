using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Text.RegularExpressions;
using Supabase.Postgrest.Interfaces;

namespace Supabase.Postgrest.Common;

internal sealed class PendingQuery
{
    internal List<IPostgrestQueryFilter> Filters { get; } = new();
    private readonly List<KeyValuePair<string, string>> rawFilters = new();
    internal List<QueryOrderer> Orderers { get; } = new();
    internal List<RelatedRows> Embeds { get; } = new();
    internal string? ColumnQuery { get; set; }
    internal string? ProjectedSelect { get; set; }
    internal RowWindow Window { get; set; } = RowWindow.Unbounded;
    internal RowRepresentation Representation { get; set; } = RowRepresentation.Default;

    internal void WriteConstraintsTo(NameValueCollection query)
    {
        foreach (var parameter in this.Filters.Select(FilterParameter.From))
            query.Add(parameter.Key, parameter.Value);

        foreach (var rawFilter in this.rawFilters)
            query.Add(rawFilter.Key, rawFilter.Value);

        if (this.Orderers.Count > 0)
            query.Add("order", OrderParameter.From(this.Orderers));

        if (this.ProjectedSelect != null)
            query["select"] = this.ProjectedSelect;
        else if (!string.IsNullOrEmpty(this.ColumnQuery) || this.Embeds.Count > 0)
            query["select"] = this.Selection();
    }

    private string Selection() =>
        string.Join(",", this.Columns().Concat(this.Embeds.Select(embed => embed.Render())));

    private IEnumerable<string> Columns() =>
        string.IsNullOrEmpty(this.ColumnQuery) ? new[] { "*" } : new[] { Regex.Replace(this.ColumnQuery!, @"\s", "") };

    internal void AddRawFilter(string columnName, string op, string criterion) =>
        this.rawFilters.Add(new KeyValuePair<string, string>(FilterKey.Of(columnName), $"{op}.{criterion}"));

    internal void Clear()
    {
        this.ColumnQuery = null;
        this.ProjectedSelect = null;
        this.Embeds.Clear();
        this.Filters.Clear();
        this.rawFilters.Clear();
        this.Orderers.Clear();
        this.Window = RowWindow.Unbounded;
        this.Representation = RowRepresentation.Default;
    }
}
