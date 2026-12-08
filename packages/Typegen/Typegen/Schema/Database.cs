namespace Supabase.Typegen.Schema;

internal sealed record Database(
    IReadOnlyList<Relation> Relations,
    IReadOnlyList<PostgresEnum> Enums,
    IReadOnlyList<RelationLink> Links,
    IReadOnlyList<DatabaseFunction> Functions);

internal enum RelationKind
{
    Table,
    View,
    MaterializedView,
    FunctionResult
}

internal sealed record Relation(
    long Id,
    string Schema,
    string Name,
    RelationKind Kind,
    IReadOnlyList<Column> Columns,
    bool IsInsertable = false,
    bool IsUpdatable = false);

internal sealed record Column(
    string Name,
    PostgresType Type,
    bool IsNullable,
    bool IsPrimaryKey = false,
    bool HasDefault = false,
    bool IsGenerated = false,
    bool IsWritable = false);

internal sealed record PostgresType(string Schema, string Name, bool IsArray);

internal sealed record PostgresEnum(string Schema, string Name, IReadOnlyList<string> Labels);

internal sealed record RelationLink(string ForeignKey, Relation Referencing, IReadOnlyList<string> Columns, Relation Referenced, bool IsOneToOne);

internal sealed record DatabaseFunction(string Schema, string Name, IReadOnlyList<FunctionArgument> Arguments, FunctionResult Result);

internal sealed record FunctionArgument(string Name, PostgresType Type, bool HasDefault);

internal enum FunctionResultKind
{
    Rows,
    Value,
    Values,
    Nothing
}

internal sealed record FunctionResult(FunctionResultKind Kind, Relation? Rows = null, PostgresType? Type = null);
