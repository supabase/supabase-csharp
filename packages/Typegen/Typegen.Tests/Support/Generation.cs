using NSubstitute;
using Supabase.Typegen;
using Supabase.Typegen.Project;

namespace Typegen.Tests.Support;

/// <summary>What one run of supabase-typegen hands back: its exit code, the code on standard output and the notes on standard error.</summary>
internal sealed record Generation(ExitCode ExitCode, string Code, string Notes)
{
    internal const string Namespace = "App.Database";

    internal static Task<Generation> OfAsync(string document) => OfAsync(document, new[] { "--namespace", Namespace });

    internal static Task<Generation> OfAsync(MetadataBuilder metadata) => OfAsync(metadata.Json());

    internal static Task<Generation> OfAsync(string document, IReadOnlyList<string> arguments) =>
        OfAsync(document, arguments, ProjectLookup.Failed("There is no .csproj."));

    internal static async Task<Generation> OfAsync(string document, IReadOnlyList<string> arguments, ProjectLookup project)
    {
        var folder = Substitute.For<IProjectFolder>();
        folder.ReadAsync(Arg.Any<CancellationToken>()).Returns(project);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = await TypegenCommand.RunAsync(arguments, new StringReader(document), output, error, folder, CancellationToken.None);
        return new Generation(code, output.ToString(), error.ToString());
    }
}
