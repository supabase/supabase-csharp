using System.Diagnostics.CodeAnalysis;
using Supabase.Typegen.Project;

namespace Supabase.Typegen;

[ExcludeFromCodeCoverage]
internal static class Program
{
    private static async Task<int> Main(string[] arguments) =>
        (int) await TypegenCommand.RunAsync(arguments, Console.In, Console.Out, Console.Error,
            new ProjectFolder(Environment.CurrentDirectory), CancellationToken.None).ConfigureAwait(false);
}
