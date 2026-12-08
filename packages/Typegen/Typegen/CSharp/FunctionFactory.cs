using Supabase.Typegen.Schema;

namespace Supabase.Typegen.CSharp;

internal static class FunctionFactory
{
    internal static void Write(SourceText text, string name, IReadOnlyList<(DatabaseFunction Function, IReadOnlyList<FunctionParameter> Parameters)> calls,
        TypeNames names, ICollection<string> notes)
    {
        var reserved = new HashSet<string>(new[] { name }.Concat(Reserved.ObjectMembers), StringComparer.Ordinal);
        var signatures = new List<(string Method, IReadOnlyList<string> Types)>();

        text.Open($"public static class {name}");
        for (var index = 0; index < calls.Count; index++)
        {
            var (function, parameters) = calls[index];
            var method = MethodOf(function, parameters, reserved, signatures, notes, name);
            if (index > 0)
                text.Blank();
            text.Line($"public static {names.FunctionOf(function)} {method}({string.Join(", ", parameters.Select(Declaration))}) =>")
                .Line($"    new({string.Join(", ", parameters.Select(parameter => parameter.Argument))});");
        }

        text.Close();
    }

    private static string MethodOf(DatabaseFunction function, IReadOnlyList<FunctionParameter> parameters, ISet<string> reserved,
        ICollection<(string Method, IReadOnlyList<string> Types)> signatures, ICollection<string> notes, string factory)
    {
        var wanted = Identifier.Pascal(function.Name);
        var types = parameters.Select(parameter => parameter.Signature).ToList();
        var method = wanted;
        for (var suffix = 2; reserved.Contains(method) || !Claim(signatures, method, types); suffix++)
            method = $"{wanted}{suffix}";

        if (method != wanted && !reserved.Contains(wanted))
            notes.Add($"{function.Schema}.{function.Name} is called with {factory}.{method}, since another overload takes the same C# parameter types.");

        return method;
    }

    private static bool Claim(ICollection<(string Method, IReadOnlyList<string> Types)> signatures, string method, IReadOnlyList<string> types)
    {
        if (signatures.Any(signature => signature.Method == method && signature.Types.SequenceEqual(types)))
            return false;

        signatures.Add((method, types));
        return true;
    }

    private static string Declaration(FunctionParameter parameter) =>
        parameter.HasDefault ? $"{parameter.Type} {parameter.Argument} = null" : $"{parameter.Type} {parameter.Argument}";
}
