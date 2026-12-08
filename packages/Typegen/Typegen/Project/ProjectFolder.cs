using System.Diagnostics;
using System.Text.Json;

namespace Supabase.Typegen.Project;

internal sealed class ProjectFolder(string directory) : IProjectFolder
{
    private const string PostgrestLibrary = "Supabase.Postgrest/";

    public async Task<ProjectLookup> ReadAsync(CancellationToken cancellationToken)
    {
        var projects = Directory.GetFiles(directory, "*.csproj").Order(StringComparer.Ordinal).ToList();
        return projects.Count switch
        {
            0 => ProjectLookup.Failed($"There is no .csproj in {directory} to read the root namespace from."),
            1 => await ReadProjectAsync(projects[0], cancellationToken).ConfigureAwait(false),
            _ => ProjectLookup.Failed($"There are several projects in {directory}: {string.Join(", ", projects.Select(Path.GetFileName))}.")
        };
    }

    private static async Task<ProjectLookup> ReadProjectAsync(string project, CancellationToken cancellationToken)
    {
        var properties = await MsBuildPropertiesAsync(project, cancellationToken).ConfigureAwait(false);
        if (properties.Problem != null)
            return ProjectLookup.Failed(properties.Problem);

        var rootNamespace = properties.Value("RootNamespace");
        return string.IsNullOrWhiteSpace(rootNamespace)
            ? ProjectLookup.Failed($"{Path.GetFileName(project)} has no RootNamespace.")
            : ProjectLookup.Found(rootNamespace, PostgrestVersionIn(properties.Value("ProjectAssetsFile")));
    }

    private static async Task<MsBuildProperties> MsBuildPropertiesAsync(string project, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            ArgumentList = { "msbuild", project, "-getProperty:RootNamespace", "-getProperty:ProjectAssetsFile" }
        };

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var error = process.StandardError.ReadToEndAsync(cancellationToken);
        await Task.WhenAll(output, error, process.WaitForExitAsync(cancellationToken)).ConfigureAwait(false);
        return process.ExitCode == 0
            ? MsBuildProperties.Of(output.Result)
            : MsBuildProperties.Failed($"`dotnet msbuild {Path.GetFileName(project)}` failed: {output.Result.Trim()} {error.Result.Trim()}");
    }

    private static string? PostgrestVersionIn(string? assetsFile) =>
        string.IsNullOrEmpty(assetsFile) || !File.Exists(assetsFile)
            ? null
            : LibrariesIn(assetsFile)
                .FirstOrDefault(library => library.StartsWith(PostgrestLibrary, StringComparison.OrdinalIgnoreCase))?[PostgrestLibrary.Length..];

    private static IEnumerable<string> LibrariesIn(string assetsFile)
    {
        using var assets = JsonDocument.Parse(File.ReadAllText(assetsFile));
        return assets.RootElement.TryGetProperty("libraries", out var libraries)
            ? libraries.EnumerateObject().Select(library => library.Name).ToList()
            : Enumerable.Empty<string>();
    }

    private sealed record MsBuildProperties(JsonElement Properties, string? Problem)
    {
        internal static MsBuildProperties Of(string output)
        {
            using var document = JsonDocument.Parse(output);
            return new MsBuildProperties(document.RootElement.GetProperty("Properties").Clone(), null);
        }

        internal static MsBuildProperties Failed(string problem) => new(default, problem);

        internal string? Value(string name) =>
            this.Properties.TryGetProperty(name, out var value) ? value.GetString() : null;
    }
}
