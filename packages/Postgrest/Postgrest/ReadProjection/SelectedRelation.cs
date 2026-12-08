using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Common;

namespace Supabase.Postgrest.ReadProjection;

internal sealed class SelectedRelation
{
    private const string EveryColumn = "*";

    private readonly Type model;
    private readonly List<string> columns = new();
    private readonly List<(MemberInfo Member, ReferenceAttribute Reference, SelectedRelation Relation)> relations = new();
    private bool readsEveryColumn;

    private SelectedRelation(Type model) => this.model = model;

    internal static string SelectOf(Type model, IEnumerable<IReadOnlyList<MemberInfo>> reads)
    {
        var row = new SelectedRelation(model);

        foreach (var path in reads)
            row.Read(path, 0);

        return row.ReadsNothing
            ? throw new ArgumentException("The selection reads no column or relation of the row.", "selection")
            : string.Join(",", row.Columns().Concat(row.Embeds().Select(embed => embed.Render())));
    }

    private bool ReadsNothing => !this.readsEveryColumn && this.columns.Count == 0 && this.relations.Count == 0;

    private void Read(IReadOnlyList<MemberInfo> path, int depth)
    {
        if (depth == path.Count)
        {
            this.readsEveryColumn = true;
            return;
        }

        var member = path[depth];

        if (ColumnOf(member) is { } column)
            this.ReadColumn(column);
        else
            this.ReadRelation(member, this.ReferenceOrThrow(member), path, depth);
    }

    private void ReadColumn(string column)
    {
        if (!this.columns.Contains(column))
            this.columns.Add(column);
    }

    private void ReadRelation(MemberInfo member, ReferenceAttribute reference, IReadOnlyList<MemberInfo> path, int depth)
    {
        var relation = this.RelationThrough(member, reference);

        if (IsToOne(member, reference) || ReadsAMemberOfEachRow(reference, path, depth + 1))
            relation.Read(path, depth + 1);
        else
            relation.readsEveryColumn = true;
    }

    private SelectedRelation RelationThrough(MemberInfo member, ReferenceAttribute reference)
    {
        var known = this.relations.FirstOrDefault(relation => relation.Member == member).Relation;

        if (known != null)
            return known;

        var relation = new SelectedRelation(reference.Model);
        this.relations.Add((member, reference, relation));
        return relation;
    }

    private ReferenceAttribute ReferenceOrThrow(MemberInfo member) =>
        member.GetCustomAttribute<ReferenceAttribute>() ?? throw new ArgumentException(
            $"The selection reads {this.model.Name}.{member.Name}, which is neither a column nor a relation: mark it with [Column], [PrimaryKey] or [Reference].",
            "selection");

    private IEnumerable<string> Columns() => this.readsEveryColumn ? new[] { EveryColumn } : this.columns;

    private IEnumerable<RelatedRows> Embeds() =>
        this.relations.Select(relation => RelatedRows.For(relation.Reference) with
        {
            Columns = relation.Relation.Columns().ToList(),
            Nested = relation.Relation.Embeds().ToList()
        });

    private static string? ColumnOf(MemberInfo member) =>
        member.GetCustomAttribute<ColumnAttribute>()?.ColumnName ?? member.GetCustomAttribute<PrimaryKeyAttribute>()?.ColumnName;

    private static bool ReadsAMemberOfEachRow(ReferenceAttribute reference, IReadOnlyList<MemberInfo> path, int depth) =>
        depth < path.Count && path[depth].DeclaringType!.IsAssignableFrom(reference.Model);

    private static bool IsToOne(MemberInfo member, ReferenceAttribute reference) =>
        ((PropertyInfo) member).PropertyType == reference.Model;
}
