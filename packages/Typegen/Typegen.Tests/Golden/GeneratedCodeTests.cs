using FluentAssertions;
using Supabase.Typegen;
using Typegen.Tests.Support;

namespace Typegen.Tests.Golden;

/// <summary>
///     The whole file generated from the GeneratorMetadata document of the <c>typegen</c> schema of the local stack
///     (<c>supabase/migrations/1751173830_postgrest_generated_types.sql</c>). Postgrest.Tests compiles the approved
///     file and queries the stack with it.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class GeneratedCodeTests : VerifyBase
{
    internal const string GoldenNamespace = "Postgrest.Tests.TypedQueries.Database";

    internal static string Scrubbed(string code) => code.Replace($"supabase-typegen {TypegenCommand.Version} ", "supabase-typegen VERSION ");

    [TestMethod]
    public async Task RunAsync_ShouldGenerateTheApprovedFile_GivenTheTypegenSchema()
    {
        var run = await Generation.OfAsync(await File.ReadAllTextAsync(Path.Combine("Data", "generator_metadata.json")),
            new[] { "--namespace", GoldenNamespace });
        run.ExitCode.Should().Be(ExitCode.Success);
        await this.Verify(Scrubbed(run.Code), "cs").UseDirectory(".").UseFileName("Generated");
    }
}
