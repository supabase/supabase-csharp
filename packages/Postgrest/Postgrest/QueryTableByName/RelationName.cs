using System;
using Supabase.Postgrest.Common;

namespace Supabase.Postgrest.QueryTableByName;

internal sealed record RelationName
{
    private RelationName(string value) => this.Value = value;

    internal string Value { get; }

    internal string Segment => PathSegment.Escape(this.Value);

    internal static RelationName Of(string? tableName) =>
        PathSegment.CanHold(tableName)
            ? new RelationName(tableName!)
            : throw new ArgumentException("The table name must be a non-empty name, not '.' or '..'.", nameof(tableName));
}
