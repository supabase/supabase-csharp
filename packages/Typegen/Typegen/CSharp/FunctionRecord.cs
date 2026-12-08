using Supabase.Typegen.Schema;

namespace Supabase.Typegen.CSharp;

internal static class FunctionRecord
{
    private const string Contracts = "global::Supabase.Postgrest.CallTypedFunction";
    private const string Function = $"{Contracts}.IPostgrestFunction";
    private const string Dictionary = "global::System.Collections.Generic.Dictionary<string, object?>";
    private const string ReadOnlyDictionary = "global::System.Collections.Generic.IReadOnlyDictionary<string, object?>";

    internal static IReadOnlyList<FunctionParameter> Write(SourceText text, DatabaseFunction function, TypeNames names, ColumnTypes types)
    {
        var name = names.FunctionOf(function);
        var scope = new NameScope(new[] { name }.Concat(Reserved.RecordMembers));
        var parameters = function.Arguments.Select(argument => FunctionParameter.Of(function, argument, types, scope)).ToList();

        text.Open($"public sealed record {name}({string.Join(", ", parameters.Select(parameter => parameter.Declaration))}) : {ContractOf(function, names, types)}")
            .Line($"string {Function}.Name => {Literal.Of(function.Name)};")
            .Blank()
            .Line($"string? {Function}.Schema => {Literal.Of(function.Schema)};")
            .Blank()
            .Open($"{ReadOnlyDictionary} {Function}.Arguments")
            .Open("get");
        WriteArguments(text, parameters);
        text.Close().Close().Close();
        return parameters;
    }

    private static string ContractOf(DatabaseFunction function, TypeNames names, ColumnTypes types) =>
        function.Result switch
        {
            { Kind: FunctionResultKind.Rows, Rows: { } rows } => $"{Contracts}.IPostgrestRowsFunction<{names.RowOf(rows)}>",
            { Kind: FunctionResultKind.Value, Type: { } type } => $"{Function}<{ResultType(function, type, types)}>",
            { Kind: FunctionResultKind.Values, Type: { } type } =>
                $"{Function}<global::System.Collections.Generic.IReadOnlyList<{ResultType(function, type, types)}>>",
            _ => Function
        };

    private static string ResultType(DatabaseFunction function, PostgresType type, ColumnTypes types) =>
        types.Of($"{function.Schema}.{function.Name}", type, true).Name;

    private static void WriteArguments(SourceText text, IReadOnlyList<FunctionParameter> parameters)
    {
        var required = parameters.Where(parameter => !parameter.HasDefault).ToList();
        if (required.Count == 0)
        {
            text.Line($"var arguments = new {Dictionary}();");
        }
        else
        {
            text.Open($"var arguments = new {Dictionary}");
            foreach (var parameter in required)
                text.Line($"[{Literal.Of(parameter.Name)}] = this.{parameter.Property},");
            text.Close("};");
        }

        foreach (var parameter in parameters.Where(parameter => parameter.HasDefault))
            text.Line($"if (this.{parameter.Property} is not null)").Line($"    arguments[{Literal.Of(parameter.Name)}] = this.{parameter.Property};");
        text.Line("return arguments;");
    }
}

internal sealed record FunctionParameter(string Name, string Type, string Signature, string Property, bool HasDefault)
{
    internal string Declaration => this.HasDefault ? $"{this.Type} {this.Property} = null" : $"{this.Type} {this.Property}";

    internal string Argument => Reserved.Parameter(Identifier.Camel(this.Property));

    internal static FunctionParameter Of(DatabaseFunction function, FunctionArgument argument, ColumnTypes types, NameScope scope)
    {
        var owner = $"{function.Schema}.{function.Name}.{argument.Name}";
        var type = types.Of(owner, argument.Type, argument.HasDefault).Name;
        var plain = types.Of(owner, argument.Type, false);
        return new FunctionParameter(argument.Name, type, plain.IsNonNullableReference ? plain.Name : type,
            scope.Claim(Identifier.Pascal(argument.Name)), argument.HasDefault);
    }
}
