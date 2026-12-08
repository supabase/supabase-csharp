using FluentAssertions;
using Typegen.Tests.Support;

namespace Typegen.Tests.Golden;

/// <summary>
///     The file generated from the <c>typegen</c> schema of the running local stack, introspected by the Supabase
///     CLI, against the approved file: it fails when the migration and the committed GeneratorMetadata fixture drift
///     apart, or when the CLI's document changes what gets generated.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class LiveSchemaTests
{
    [TestMethod]
    public async Task RunAsync_ShouldGenerateTheApprovedFile_GivenTheLiveTypegenSchema()
    {
        var run = await Generation.OfAsync(await LocalStackSchema.DocumentAsync("typegen"),
            new[] { "--namespace", GeneratedCodeTests.GoldenNamespace });
        GeneratedCodeTests.Scrubbed(run.Code).Should().Be(await File.ReadAllTextAsync(Path.Combine("Golden", "Generated.verified.cs")),
            "the committed fixture must describe the schema the migration creates");
    }
}
