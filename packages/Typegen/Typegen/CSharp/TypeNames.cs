using Supabase.Typegen.Schema;

namespace Supabase.Typegen.CSharp;

internal sealed class TypeNames
{
    private const string DefaultSchema = "public";

    private readonly Dictionary<Relation, string> rows = new();
    private readonly Dictionary<Relation, string> inserts = new();
    private readonly Dictionary<Relation, string> updates = new();
    private readonly Dictionary<(string Schema, string Name), string> enums = new();
    private readonly Dictionary<DatabaseFunction, string> functions = new();
    private readonly Dictionary<string, string> factories = new();

    private TypeNames()
    {
    }

    internal IReadOnlyDictionary<(string Schema, string Name), string> Enums => this.enums;

    internal static TypeNames For(Database database)
    {
        var names = new TypeNames();
        var scope = new NameScope(Array.Empty<string>());

        foreach (var relation in database.Relations)
            names.rows[relation] = scope.Claim(Qualified(relation.Schema, relation.Name));

        foreach (var relation in database.Relations)
        {
            if (relation.IsInsertable)
                names.inserts[relation] = scope.Claim($"{names.rows[relation]}Insert");
            if (relation.IsUpdatable)
                names.updates[relation] = scope.Claim($"{names.rows[relation]}Update");
        }

        foreach (var type in database.Enums)
            names.enums[(type.Schema, type.Name)] = scope.Claim(Qualified(type.Schema, type.Name));

        foreach (var function in database.Functions)
        {
            if (function.Result.Rows is { Kind: RelationKind.FunctionResult } rows)
                names.rows[rows] = scope.Claim($"{Qualified(function.Schema, function.Name)}Row");
            names.functions[function] = scope.Claim($"{Qualified(function.Schema, function.Name)}Function");
        }

        foreach (var schema in database.Functions.Select(function => function.Schema).Distinct())
            names.factories[schema] = scope.Claim(schema == DefaultSchema ? "DatabaseFunctions" : $"{Identifier.Pascal(schema)}Functions");

        return names;
    }

    internal string RowOf(Relation relation) => this.rows[relation];

    internal string InsertOf(Relation relation) => this.inserts[relation];

    internal string UpdateOf(Relation relation) => this.updates[relation];

    internal string FunctionOf(DatabaseFunction function) => this.functions[function];

    internal string FactoryOf(string schema) => this.factories[schema];

    private static string Qualified(string schema, string name) =>
        schema == DefaultSchema ? Identifier.Pascal(name) : $"{Identifier.Pascal(schema)}{Identifier.Pascal(name)}";
}
