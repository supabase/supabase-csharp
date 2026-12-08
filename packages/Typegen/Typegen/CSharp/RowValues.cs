using Supabase.Typegen.Schema;

namespace Supabase.Typegen.CSharp;

internal static class RowValues
{
    private const string Dictionary = "global::System.Collections.Generic.Dictionary<string, object?>";
    private const string ReadOnlyDictionary = "global::System.Collections.Generic.IReadOnlyDictionary<string, object?>";

    private static readonly string[] RecordMembers =
    {
        "EqualityContract", "Equals", "GetHashCode", "ToString", "PrintMembers", "Deconstruct",
        "GetType", "MemberwiseClone", "ReferenceEquals", "Finalize"
    };

    internal static void WriteInsert(SourceText text, Relation relation, TypeNames names, ColumnTypes types) =>
        Write(text, relation, types, names.InsertOf(relation),
            $"global::Supabase.Postgrest.WriteRowValues.IPostgrestInsert<{names.RowOf(relation)}>",
            column => relation.Kind == RelationKind.Table && !column.IsNullable && !column.HasDefault);

    internal static void WriteUpdate(SourceText text, Relation relation, TypeNames names, ColumnTypes types) =>
        Write(text, relation, types, names.UpdateOf(relation),
            $"global::Supabase.Postgrest.WriteRowValues.IPostgrestUpdate<{names.RowOf(relation)}>",
            _ => false);

    private static void Write(SourceText text, Relation relation, ColumnTypes types, string name, string contract,
        Func<Column, bool> isRequired)
    {
        var scope = new NameScope(new[] { name }.Concat(RecordMembers));
        var columns = relation.Columns.Where(column => column.IsWritable && !column.IsGenerated)
            .Select(column => WrittenColumn.Of(relation, column, types, scope, isRequired(column)))
            .ToList();
        var required = columns.Where(column => column.IsRequired).ToList();
        var optional = columns.Where(column => !column.IsRequired).ToList();

        text.Open($"public sealed record {name}{Parameters(required)} : {contract}");
        foreach (var column in optional)
            WriteOptional(text, column);
        WriteValues(text, contract, required, optional);
        text.Close();
    }

    private static string Parameters(IReadOnlyList<WrittenColumn> required) =>
        required.Count == 0 ? string.Empty : $"({string.Join(", ", required.Select(column => $"{column.Type.Name} {column.Property}"))})";

    private static void WriteOptional(SourceText text, WrittenColumn column)
    {
        text.Line(column.Type.IsNonNullableReference
                ? $"private {column.Type.Name} {column.ValueField} = default!;"
                : $"private {column.Type.Name} {column.ValueField};")
            .Line($"private bool {column.IsSetField};")
            .Blank()
            .Open($"public {column.Type.Name} {column.Property}")
            .Line($"get => this.{column.ValueField};")
            .Open("init")
            .Line($"this.{column.ValueField} = value;")
            .Line($"this.{column.IsSetField} = true;")
            .Close()
            .Close()
            .Blank();
    }

    private static void WriteValues(SourceText text, string contract, IReadOnlyList<WrittenColumn> required,
        IReadOnlyList<WrittenColumn> optional)
    {
        text.Open($"{ReadOnlyDictionary} {contract}.Values").Open("get");
        if (required.Count == 0)
        {
            text.Line($"var values = new {Dictionary}();");
        }
        else
        {
            text.Open($"var values = new {Dictionary}");
            foreach (var column in required)
                text.Line($"[{Literal.Of(column.Name)}] = this.{column.Property},");
            text.Close("};");
        }

        foreach (var column in optional)
            text.Line($"if (this.{column.IsSetField})").Line($"    values[{Literal.Of(column.Name)}] = this.{column.ValueField};");
        text.Line("return values;").Close().Close();
    }

    private sealed record WrittenColumn(string Name, CSharpType Type, string Property, bool IsRequired, string? ValueField, string? IsSetField)
    {
        internal static WrittenColumn Of(Relation relation, Column column, ColumnTypes types, NameScope scope, bool isRequired)
        {
            var property = scope.Claim(Identifier.Pascal(column.Name));
            var field = Identifier.Camel(property);
            return isRequired
                ? new WrittenColumn(column.Name, types.WrittenOf(relation, column), property, true, null, null)
                : new WrittenColumn(column.Name, types.WrittenOf(relation, column), property, false, scope.Claim($"{field}Value"), scope.Claim($"{field}IsSet"));
        }
    }
}
