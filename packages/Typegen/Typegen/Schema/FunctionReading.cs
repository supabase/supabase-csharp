using Supabase.Typegen.Metadata;

namespace Supabase.Typegen.Schema;

internal static class FunctionReading
{
    private const string Catalog = "pg_catalog";
    private const string Void = "void";
    private static readonly string[] JsonTypes = { "json", "jsonb" };

    internal static IReadOnlyList<DatabaseFunction> From(GeneratorMetadata metadata, IReadOnlyList<Relation> relations,
        ICollection<string> notes)
    {
        if (metadata.RpcFunctions is null)
        {
            notes.Add("the document lists no rpcFunctions, so no function calls are generated: update the Supabase CLI.");
            return Array.Empty<DatabaseFunction>();
        }

        var byId = relations.ToDictionary(relation => relation.Id);
        return metadata.RpcFunctions
            .OrderBy(function => function.Schema, StringComparer.Ordinal)
            .ThenBy(function => function.Name, StringComparer.Ordinal)
            .SelectMany(function => function.Overloads.Select(overload => Callable(function, overload, byId, notes)))
            .OfType<DatabaseFunction>()
            .ToList();
    }

    private static DatabaseFunction? Callable(MetadataRpcFunction function, MetadataOverload overload,
        IReadOnlyDictionary<long, Relation> relations, ICollection<string> notes)
    {
        var reason = overload.Error ?? ArgumentProblem(overload.Args) ?? ResultProblem(overload, relations);
        if (reason != null)
        {
            notes.Add($"{function.Schema}.{function.Name}({string.Join(", ", overload.Args.Select(Label))}) gets no function call: {reason}");
            return null;
        }

        return new DatabaseFunction(function.Schema, function.Name,
            overload.Args.Where(argument => !argument.HasDefault).Concat(overload.Args.Where(argument => argument.HasDefault))
                .Select(argument => new FunctionArgument(argument.Name, DatabaseReading.TypeOf(argument.TypeSchema, argument.Format), argument.HasDefault))
                .ToList(),
            ResultOf(function, overload, relations));
    }

    private static string? ArgumentProblem(IReadOnlyList<MetadataArgument> arguments) =>
        arguments switch
        {
            [{ Name: "" } only] when only.TypeSchema == Catalog && JsonTypes.Contains(only.Format) =>
                "it takes the whole body as one unnamed json parameter, which a typed call does not send.",
            _ when arguments.Any(argument => argument.RelationId != null) =>
                "it takes a row, which a typed call does not send.",
            _ when arguments.Any(argument => argument.Name.Length == 0) =>
                "it has an unnamed parameter, which PostgREST cannot pass by name.",
            _ => null
        };

    private static string? ResultProblem(MetadataOverload overload, IReadOnlyDictionary<long, Relation> relations) =>
        overload switch
        {
            { Returns.Columns: not null } => null,
            { Returns.RelationId: { } id } when !relations.ContainsKey(id) =>
                $"it returns rows of {overload.Returns.TypeSchema}.{overload.Returns.Format}, which this file does not declare.",
            { Returns.RelationId: null, SetofOptions: { } rows } =>
                $"it returns rows of {overload.Returns.TypeSchema}.{rows.To}, which this file does not declare.",
            { Returns.RelationId: not null, IsSetReturning: false } =>
                "it returns a single row, which PostgREST answers with every field null when there is none.",
            { Returns: { Format: "record", TypeSchema: Catalog } } =>
                "it returns a record whose columns the document does not describe.",
            _ => null
        };

    private static FunctionResult ResultOf(MetadataRpcFunction function, MetadataOverload overload, IReadOnlyDictionary<long, Relation> relations) =>
        overload.Returns switch
        {
            { Columns: { } columns } => new FunctionResult(FunctionResultKind.Rows, ResultRelation(function, columns)),
            { RelationId: { } id } => new FunctionResult(FunctionResultKind.Rows, relations[id]),
            { Format: Void, TypeSchema: Catalog } => new FunctionResult(FunctionResultKind.Nothing),
            var value => new FunctionResult(overload.IsSetReturning ? FunctionResultKind.Values : FunctionResultKind.Value,
                Type: DatabaseReading.TypeOf(value.TypeSchema, value.Format))
        };

    private static Relation ResultRelation(MetadataRpcFunction function, IReadOnlyList<MetadataReturnColumn> columns) =>
        new(0, function.Schema, function.Name, RelationKind.FunctionResult,
            columns.Select(column => new Column(column.Name, DatabaseReading.TypeOf(column.TypeSchema, column.Format),
                column.IsNullable ?? true)).ToList());

    private static string Label(MetadataArgument argument) =>
        argument.Name.Length == 0 ? $"{argument.TypeSchema}.{argument.Format}" : $"{argument.Name} {argument.TypeSchema}.{argument.Format}";
}
