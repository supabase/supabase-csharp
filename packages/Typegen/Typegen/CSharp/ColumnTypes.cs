using Supabase.Typegen.Schema;

namespace Supabase.Typegen.CSharp;

internal sealed class ColumnTypes(IReadOnlyDictionary<(string Schema, string Name), string> enums, ICollection<string> notes)
{
    private const string Catalog = "pg_catalog";
    private const string JsonElement = "global::System.Text.Json.JsonElement";
    private const string ServerTimeOr = "global::Supabase.Postgrest.WriteServerTime.ServerTimeOr";

    private static readonly HashSet<string> ServerTimes = new(StringComparer.Ordinal) { "date", "time", "timestamp", "timestamptz" };

    private static readonly Dictionary<string, (string Name, bool IsValueType)> Builtins = new()
    {
        ["bool"] = ("bool", true),
        ["int2"] = ("short", true),
        ["int4"] = ("int", true),
        ["int8"] = ("long", true),
        ["float4"] = ("float", true),
        ["float8"] = ("double", true),
        ["numeric"] = ("decimal", true),
        ["uuid"] = ("global::System.Guid", true),
        ["date"] = ("global::System.DateTime", true),
        ["timestamp"] = ("global::System.DateTime", true),
        ["timestamptz"] = ("global::System.DateTimeOffset", true),
        ["time"] = ("global::System.TimeSpan", true),
        ["json"] = (JsonElement, true),
        ["jsonb"] = (JsonElement, true),
        ["int4range"] = ("global::Supabase.Postgrest.IntRange", false),
        ["text"] = ("string", false),
        ["varchar"] = ("string", false),
        ["bpchar"] = ("string", false),
        ["char"] = ("string", false),
        ["citext"] = ("string", false),
        ["name"] = ("string", false),
        ["timetz"] = ("string", false),
        ["interval"] = ("string", false),
        ["bytea"] = ("string", false),
        ["inet"] = ("string", false),
        ["cidr"] = ("string", false),
        ["macaddr"] = ("string", false),
        ["money"] = ("string", false),
        ["xml"] = ("string", false),
        ["tsvector"] = ("string", false)
    };

    internal CSharpType Of(Relation relation, Column column) =>
        this.Of($"{relation.Schema}.{relation.Name}.{column.Name}", column.Type, column.IsNullable);

    internal CSharpType Of(string owner, PostgresType type, bool isNullable)
    {
        var (element, isValueType) = this.ElementOf(owner, type);
        return type.IsArray
            ? CSharpType.Of($"global::System.Collections.Generic.IReadOnlyList<{element}>", false, isNullable)
            : CSharpType.Of(element, isValueType, isNullable);
    }

    internal CSharpType WrittenOf(Relation relation, Column column) =>
        column.Type is { Schema: Catalog, IsArray: false } type && ServerTimes.Contains(type.Name)
            ? CSharpType.Of($"{ServerTimeOr}<{Builtins[type.Name].Name}>", true, column.IsNullable)
            : this.Of(relation, column);

    private (string Name, bool IsValueType) ElementOf(string owner, PostgresType type)
    {
        if (enums.TryGetValue((type.Schema, type.Name), out var enumName))
            return (enumName, true);

        if (type.Schema == Catalog && Builtins.TryGetValue(type.Name, out var builtin))
            return builtin;

        notes.Add($"{owner}: type {type.Schema}.{type.Name} is read as JsonElement.");
        return (JsonElement, true);
    }
}
