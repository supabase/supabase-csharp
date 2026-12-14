using System.Diagnostics;

namespace Typegen.Tests.Support;

/// <summary>
///     Reads the GeneratorMetadata document of a schema of the running local stack with
///     <c>supabase gen types --lang json --local</c>, which needs the Supabase CLI 3.6 or newer on the path. It reads
///     <c>json</c>, not <c>csharp</c>: <c>csharp</c> would run the released tool, not the generator under test.
/// </summary>
internal static class LocalStackSchema
{
    internal static async Task<string> DocumentAsync(string schema)
    {
        var start = new ProcessStartInfo("supabase")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = RepositoryRoot(),
            ArgumentList = { "gen", "types", "--lang", "json", "--local", "--schema", schema }
        };
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return process.ExitCode == 0
            ? await output
            : throw new InvalidOperationException($"`supabase gen types --lang json` exited with {process.ExitCode}: {await error}");
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "supabase", "config.toml")))
            directory = directory.Parent ?? throw new InvalidOperationException("No supabase/config.toml above the test output.");
        return directory.FullName;
    }
}
