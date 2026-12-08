namespace Supabase.Typegen.Schema;

internal sealed record Database(IReadOnlyList<Relation> Relations, IReadOnlyList<PostgresEnum> Enums, IReadOnlyList<RelationLink> Links);

internal enum RelationKind
{
    Table,
    View,
    MaterializedView
}

internal sealed record Relation(
    string Schema,
    string Name,
    RelationKind Kind,
    IReadOnlyList<Column> Columns,
    bool IsInsertable,
    bool IsUpdatable);

internal sealed record Column(
    string Name,
    PostgresType Type,
    bool IsNullable,
    bool IsPrimaryKey,
    bool HasDefault,
    bool IsGenerated,
    bool IsWritable);

internal sealed record PostgresType(string Schema, string Name, bool IsArray);

internal sealed record PostgresEnum(string Schema, string Name, IReadOnlyList<string> Labels);

internal sealed record RelationLink(string ForeignKey, Relation Referencing, IReadOnlyList<string> Columns, Relation Referenced, bool IsOneToOne);
