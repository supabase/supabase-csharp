using System.Reflection;
using Supabase.Typegen.CSharp;
using Supabase.Typegen.Metadata;
using Supabase.Typegen.Project;
using Supabase.Typegen.Schema;

namespace Supabase.Typegen;

internal static class TypegenCommand
{
    private const string NamespaceSuffix = ".Database";

    internal static string Version { get; } = VersionOf(typeof(TypegenCommand).Assembly);

    internal static async Task<ExitCode> RunAsync(IReadOnlyList<string> arguments, TextReader input, TextWriter output,
        TextWriter error, IProjectFolder folder, CancellationToken cancellationToken)
    {
        if (Arguments.Parse(arguments) is not { } options)
            return await FailAsync(error, Arguments.Usage, ExitCode.UsageError).ConfigureAwait(false);

        if (options.NamespaceProblem is { } problem)
            return await FailAsync(error, problem, ExitCode.UsageError).ConfigureAwait(false);

        GeneratorMetadata metadata;
        try
        {
            metadata = MetadataDocument.Read(await input.ReadToEndAsync(cancellationToken).ConfigureAwait(false));
        }
        catch (RejectedDocumentException rejection)
        {
            return await FailAsync(error, rejection.Message, ExitCode.RejectedDocument).ConfigureAwait(false);
        }

        var project = await folder.ReadAsync(cancellationToken).ConfigureAwait(false);
        var @namespace = options.Namespace ?? NamespaceOf(project);
        if (@namespace is null)
            return await FailAsync(error, $"{project.Problem} Pass --csharp-namespace <namespace> to supabase gen types, or --namespace <namespace> to supabase-typegen, to name the namespace of the generated types.", ExitCode.UsageError)
                .ConfigureAwait(false);

        var notes = new List<string>();
        notes.AddRange(VersionNotes(project));
        var code = CSharpFile.Of(DatabaseReading.From(metadata, notes), @namespace, Version, notes);

        foreach (var note in notes.Distinct())
            await error.WriteLineAsync($"note: {note}").ConfigureAwait(false);
        await output.WriteAsync(code).ConfigureAwait(false);
        return ExitCode.Success;
    }

    private static string? NamespaceOf(ProjectLookup project) =>
        project.RootNamespace is null ? null : $"{project.RootNamespace}{NamespaceSuffix}";

    private static IEnumerable<string> VersionNotes(ProjectLookup project)
    {
        if (project.RootNamespace is null || project.PostgrestVersion == Version)
            yield break;

        yield return project.PostgrestVersion is null
            ? $"the project doesn't reference Supabase.Postgrest, or isn't restored: the generated code needs Supabase.Postgrest {Version}."
            : $"the project references Supabase.Postgrest {project.PostgrestVersion} and supabase-typegen is {Version}: install supabase-typegen {project.PostgrestVersion} so the generated code matches the project.";
    }

    private static async Task<ExitCode> FailAsync(TextWriter error, string message, ExitCode code)
    {
        await error.WriteLineAsync(message).ConfigureAwait(false);
        return code;
    }

    private static string VersionOf(Assembly assembly) =>
        assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
}
