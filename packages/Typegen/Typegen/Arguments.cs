using System.Text.RegularExpressions;

namespace Supabase.Typegen;

internal sealed partial record Arguments(string? Namespace)
{
    internal const string Usage =
        "Usage: supabase gen types --lang csharp [--csharp-namespace <namespace>]\n" +
        "   or: supabase gen types --lang json | supabase-typegen [--namespace <namespace>]\n" +
        "Reads a GeneratorMetadata document on standard input and writes C# for Supabase.Postgrest on standard output.\n" +
        "  --csharp-namespace, --namespace <namespace>   the namespace of the generated types; defaults to <RootNamespace>.Database of the project in the current directory";

    internal static Arguments? Parse(IReadOnlyList<string> arguments) =>
        arguments switch
        {
            [] => new Arguments((string?) null),
            ["--namespace", var name] => new Arguments(name),
            _ => null
        };

    internal string? NamespaceProblem =>
        this.Namespace is null || NamespacePattern().IsMatch(this.Namespace)
            ? null
            : $"'{this.Namespace}' is not a C# namespace: use identifiers separated by dots, such as MyApp.Database.";

    [GeneratedRegex(@"^[\p{L}_][\p{L}\p{N}_]*(\.[\p{L}_][\p{L}\p{N}_]*)*$")]
    private static partial Regex NamespacePattern();
}
