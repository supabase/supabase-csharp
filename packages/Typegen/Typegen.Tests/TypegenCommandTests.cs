using FluentAssertions;
using FluentAssertions.Execution;
using NSubstitute;
using Supabase.TestSupport;
using Supabase.Typegen;
using Supabase.Typegen.Project;
using Typegen.Tests.Support;

namespace Typegen.Tests;

/// <summary>
///     The command line of supabase-typegen: the arguments it takes, the exit code of each outcome, the namespace
///     it writes into, and the notes it prints on standard error.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class TypegenCommandTests
{
    private static readonly string Document = new MetadataBuilder().Table("books", new ColumnSpec("id", "int8")).Json();

    [TestMethod]
    public async Task RunAsync_ShouldWriteTheCodeIntoTheNamespace_GivenANamespace() =>
        (await Generation.OfAsync(Document)).Should().Match<Generation>(run =>
            run.ExitCode == ExitCode.Success && run.Code.Contains("namespace App.Database\n{\n") && run.Notes.Length == 0);

    [TestMethod]
    public async Task RunAsync_ShouldWriteIntoTheDatabaseNamespaceOfTheProject_GivenNoNamespace() =>
        (await Generation.OfAsync(Document, Array.Empty<string>(), ProjectLookup.Found("Shop.Api", TypegenCommand.Version)))
        .Code.Should().Contain("namespace Shop.Api.Database\n");

    [TestMethod]
    public async Task RunAsync_ShouldPreferTheNamespaceGiven_GivenAProjectToo() =>
        (await Generation.OfAsync(Document, new[] { "--namespace", "Given.Types" }, ProjectLookup.Found("Shop.Api", TypegenCommand.Version)))
        .Code.Should().Contain("namespace Given.Types\n");

    [TestMethod]
    public async Task RunAsync_ShouldFailAsAUsageError_GivenNoNamespaceAndNoProject()
    {
        var run = await Generation.OfAsync(Document, Array.Empty<string>(), ProjectLookup.Failed("There is no .csproj in /app."));
        using var scope = new AssertionScope();
        run.ExitCode.Should().Be(ExitCode.UsageError);
        run.Code.Should().BeEmpty();
        run.Notes.Should().Be("There is no .csproj in /app. Pass --csharp-namespace <namespace> to supabase gen types, or --namespace <namespace> to supabase-typegen, to name the namespace of the generated types.\n");
    }

    [TestMethod]
    [DataRow("--name", "App")]
    [DataRow("--namespace")]
    [DataRow("--namespace", "App", "Other")]
    public async Task RunAsync_ShouldPrintTheUsage_GivenArgumentsItDoesNotTake(params string[] arguments)
    {
        var run = await Generation.OfAsync(Document, arguments);
        using var scope = new AssertionScope();
        run.ExitCode.Should().Be(ExitCode.UsageError);
        run.Code.Should().BeEmpty();
        run.Notes.Should().StartWith("Usage: supabase gen types --lang csharp [--csharp-namespace <namespace>]\n   or: supabase gen types --lang json | supabase-typegen [--namespace <namespace>]\n");
        run.Notes.Should().Contain("\n  --csharp-namespace, --namespace <namespace>   the namespace of the generated types;");
    }

    [TestMethod]
    [DataRow("1App")]
    [DataRow("App..Types")]
    [DataRow("App.")]
    [DataRow("App Types")]
    public async Task RunAsync_ShouldFailAsAUsageError_GivenANamespaceThatIsNotACSharpNamespace(string @namespace)
    {
        var run = await Generation.OfAsync(Document, new[] { "--namespace", @namespace });
        using var scope = new AssertionScope();
        run.ExitCode.Should().Be(ExitCode.UsageError);
        run.Code.Should().BeEmpty();
        run.Notes.Should().Be($"'{@namespace}' is not a C# namespace: use identifiers separated by dots, such as MyApp.Database.\n");
    }

    [TestMethod]
    [DataRow("_App.Types2")]
    [DataRow("Étude.Données")]
    public async Task RunAsync_ShouldTakeTheNamespace_GivenIdentifiersSeparatedByDots(string @namespace) =>
        (await Generation.OfAsync(Document, new[] { "--namespace", @namespace })).Code.Should().Contain($"namespace {@namespace}\n");

    [TestMethod]
    public async Task RunAsync_ShouldRejectTheDocument_GivenAnotherVersion()
    {
        var run = await Generation.OfAsync(new MetadataBuilder().Version(2).Json());
        using var scope = new AssertionScope();
        run.ExitCode.Should().Be(ExitCode.RejectedDocument);
        run.Code.Should().BeEmpty();
        run.Notes.Should().Be("The GeneratorMetadata document is version 2; supabase-typegen reads version 1. Update supabase-typegen and the Supabase CLI so both agree.\n");
    }

    [TestMethod]
    [DataRow("{ not json")]
    [DataRow("""{"version":1}""")]
    public async Task RunAsync_ShouldRejectTheDocument_GivenAMalformedDocument(string document)
    {
        var run = await Generation.OfAsync(document);
        using var scope = new AssertionScope();
        run.ExitCode.Should().Be(ExitCode.RejectedDocument);
        run.Notes.Should().StartWith("The GeneratorMetadata document is malformed: ");
    }

    [TestMethod]
    public async Task RunAsync_ShouldRejectTheDocument_GivenNull() =>
        (await Generation.OfAsync("null")).Should().Match<Generation>(run =>
            run.ExitCode == ExitCode.RejectedDocument && run.Notes == "The GeneratorMetadata document is null.\n");

    [TestMethod]
    public async Task RunAsync_ShouldNoteTheVersions_GivenAProjectOnAnotherSupabasePostgrest() =>
        (await Generation.OfAsync(Document, Array.Empty<string>(), ProjectLookup.Found("Shop", "7.0.0"))).Notes.Should().Be(
            $"note: the project references Supabase.Postgrest 7.0.0 and supabase-typegen is {TypegenCommand.Version}: install supabase-typegen 7.0.0 so the generated code matches the project.\n");

    [TestMethod]
    public async Task RunAsync_ShouldNoteTheMissingReference_GivenAProjectWithoutSupabasePostgrest() =>
        (await Generation.OfAsync(Document, Array.Empty<string>(), ProjectLookup.Found("Shop", null))).Notes.Should().Be(
            $"note: the project doesn't reference Supabase.Postgrest, or isn't restored: the generated code needs Supabase.Postgrest {TypegenCommand.Version}.\n");

    [TestMethod]
    public async Task RunAsync_ShouldNoteNothingAboutTheVersions_GivenNoProject() =>
        (await Generation.OfAsync(Document)).Notes.Should().BeEmpty("without a project there is no version to compare");

    [TestMethod]
    public async Task RunAsync_ShouldNoteEachProblemOnce_GivenAColumnWrittenByEveryRecord() =>
        (await Generation.OfAsync(new MetadataBuilder().Table("places", new ColumnSpec("spot", "point")))).Notes
        .Should().Be("note: public.places.spot: type pg_catalog.point is read as JsonElement.\n");

    [TestMethod]
    public void Version_ShouldBeTheVersionOfTheTool_GivenNoBuildMetadata() =>
        TypegenCommand.Version.Should().MatchRegex(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$");

    [TestMethod]
    [DataRow(true, false, false, false, "7.0.0", false)]
    [DataRow(false, false, true, false, null, true)]
    [DataRow(false, true, false, false, null, false)]
    [DataRow(false, false, true, false, "none", false)]
    [DataRow(false, false, true, false, "7.0.0", false)]
    [DataRow(false, false, false, true, null, false)]
    public void RunAsync_ShouldComplete_GivenACallerThatBlocksOnItsContext(bool slowInput, bool slowFolder, bool slowError, bool slowOutput,
        string? version, bool rejectedDocument) =>
        BlockingCaller.Completes(() => RunAsync(new SlowStreams(slowInput, slowFolder, slowError, slowOutput), version, rejectedDocument))
            .Should().BeTrue("a tool's awaits must not capture the caller's synchronization context");

    [TestMethod]
    public void RunAsync_ShouldComplete_GivenACallerThatBlocksOnItsContextAndArgumentsItDoesNotTake() =>
        BlockingCaller.Completes(() => TypegenCommand.RunAsync(new[] { "--help" }, new StringReader(Document), StringWriter.Null,
                Writer(true), Folder(false, ProjectLookup.Failed("none")), CancellationToken.None))
            .Should().BeTrue("a tool's awaits must not capture the caller's synchronization context");

    private static Task<ExitCode> RunAsync(SlowStreams slow, string? version, bool rejectedDocument)
    {
        var input = Substitute.For<TextReader>();
        var document = rejectedDocument ? "null" : Document;
        input.ReadToEndAsync(Arg.Any<CancellationToken>()).Returns(_ => slow.Input ? Later(document) : Task.FromResult(document));
        var project = version switch
        {
            null => ProjectLookup.Found("Shop", TypegenCommand.Version),
            "none" => ProjectLookup.Failed("There is no .csproj."),
            _ => ProjectLookup.Found("Shop", version)
        };
        return TypegenCommand.RunAsync(Array.Empty<string>(), input, Writer(slow.Output), Writer(slow.Error), Folder(slow.Folder, project),
            CancellationToken.None);
    }

    private static TextWriter Writer(bool slow)
    {
        var writer = Substitute.For<TextWriter>();
        writer.WriteAsync(Arg.Any<string?>()).Returns(_ => slow ? Later(0) : Task.CompletedTask);
        writer.WriteLineAsync(Arg.Any<string?>()).Returns(_ => slow ? Later(0) : Task.CompletedTask);
        return writer;
    }

    private static IProjectFolder Folder(bool slow, ProjectLookup project)
    {
        var folder = Substitute.For<IProjectFolder>();
        folder.ReadAsync(Arg.Any<CancellationToken>()).Returns(_ => slow ? Later(project) : Task.FromResult(project));
        return folder;
    }

    private static Task<T> Later<T>(T value) =>
        Task.Delay(TimeSpan.FromMilliseconds(20)).ContinueWith(_ => value, TaskScheduler.Default);

    private sealed record SlowStreams(bool Input, bool Folder, bool Error, bool Output);
}
