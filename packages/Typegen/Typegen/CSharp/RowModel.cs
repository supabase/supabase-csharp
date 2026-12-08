using Supabase.Typegen.Schema;

namespace Supabase.Typegen.CSharp;

internal static class RowModel
{
    private const string Attributes = "global::Supabase.Postgrest.Attributes";

    private static readonly string[] BaseModelMembers =
    {
        "BaseUrl", "RequestClientOptions", "Update", "Delete", "TableName", "PrimaryKey",
        "Equals", "GetHashCode", "ToString", "GetType", "MemberwiseClone", "ReferenceEquals", "Finalize"
    };

    internal static void Write(SourceText text, Relation relation, TypeNames names, ColumnTypes types,
        IEnumerable<RelationProperty> relations)
    {
        var name = names.RowOf(relation);
        var scope = new NameScope(new[] { name }.Concat(BaseModelMembers));
        var members = relation.Columns.Select(column => ColumnMember(relation, column, types, scope))
            .Concat(relations.Select(property => RelationMember(property, names, scope)))
            .ToList();

        text.Line($"[{Attributes}.Table({Literal.Of(relation.Name)}, Schema = {Literal.Of(relation.Schema)})]")
            .Open($"public sealed class {name} : global::Supabase.Postgrest.Models.BaseModel");
        for (var index = 0; index < members.Count; index++)
        {
            if (index > 0)
                text.Blank();
            text.Line(members[index].Attribute).Line(members[index].Declaration);
        }

        text.Close();
    }

    private static (string Attribute, string Declaration) ColumnMember(Relation relation, Column column, ColumnTypes types, NameScope scope)
    {
        var type = types.Of(relation, column);
        return (ColumnAttribute(column), Property(type.Name, scope.Claim(Identifier.Pascal(column.Name)), type.IsNonNullableReference));
    }

    private static string ColumnAttribute(Column column) =>
        !column.IsPrimaryKey
            ? $"[{Attributes}.Column({Literal.Of(column.Name)})]"
            : column.HasDefault || column.IsGenerated
                ? $"[{Attributes}.PrimaryKey({Literal.Of(column.Name)})]"
                : $"[{Attributes}.PrimaryKey({Literal.Of(column.Name)}, shouldInsert: true)]";

    private static (string Attribute, string Declaration) RelationMember(RelationProperty property, TypeNames names, NameScope scope)
    {
        var target = names.RowOf(property.Target);
        return ($"[{Attributes}.Reference(typeof({target}), {Attributes}.ReferenceAttribute.JoinType.Left, includeInQuery: false, foreignKey: {Literal.Of(property.ForeignKey)})]",
            Property(property.IsToMany ? $"global::System.Collections.Generic.IReadOnlyList<{target}>?" : $"{target}?", scope.Claim(property.Name), false));
    }

    private static string Property(string type, string name, bool needsInitializer) =>
        needsInitializer ? $"public {type} {name} {{ get; init; }} = default!;" : $"public {type} {name} {{ get; init; }}";
}
