using FluentAssertions;
using Supabase.TestSupport;
using Supabase.Typegen.Project;

namespace Typegen.Tests.Project;

/// <summary>
///     What supabase-typegen reads from the project in its working directory through <c>dotnet msbuild</c>: the root
///     namespace and the restored Supabase.Postgrest version, and the problem when there is no single project to read.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ProjectFolderTests
{
    private const string Project = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net8.0</TargetFramework>
            <RootNamespace>Shop.Api</RootNamespace>
          </PropertyGroup>
        </Project>
        """;

    private DirectoryInfo folder = null!;

    [TestInitialize]
    public void CreateTheFolder() => this.folder = Directory.CreateTempSubdirectory("typegen-project-");

    [TestCleanup]
    public void RemoveTheFolder() => this.folder.Delete(true);

    private Task<ProjectLookup> ReadAsync() => new ProjectFolder(this.folder.FullName).ReadAsync(CancellationToken.None);

    private void Write(string name, string content)
    {
        var path = Path.Combine(this.folder.FullName, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    [TestMethod]
    public async Task ReadAsync_ShouldFail_GivenNoProject() =>
        (await this.ReadAsync()).Should().Be(ProjectLookup.Failed($"There is no .csproj in {this.folder.FullName} to read the root namespace from."));

    [TestMethod]
    public async Task ReadAsync_ShouldFail_GivenSeveralProjects()
    {
        this.Write("Web.csproj", Project);
        this.Write("Api.csproj", Project);
        (await this.ReadAsync()).Should().Be(ProjectLookup.Failed($"There are several projects in {this.folder.FullName}: Api.csproj, Web.csproj."));
    }

    [TestMethod]
    public async Task ReadAsync_ShouldReadTheRootNamespace_GivenAProjectNotRestored()
    {
        this.Write("Api.csproj", Project);
        this.Write("README.md", "# Api");
        (await this.ReadAsync()).Should().Be(ProjectLookup.Found("Shop.Api", null));
    }

    [TestMethod]
    public async Task ReadAsync_ShouldReadTheSupabasePostgrestVersion_GivenARestoredProject()
    {
        this.Write("Api.csproj", Project);
        this.Write(Path.Combine("obj", "project.assets.json"), """{"libraries":{"Supabase.Core/8.1.0":{},"supabase.postgrest/8.2.0":{}}}""");
        (await this.ReadAsync()).Should().Be(ProjectLookup.Found("Shop.Api", "8.2.0"));
    }

    [TestMethod]
    public async Task ReadAsync_ShouldReadNoVersion_GivenARestoredProjectWithoutSupabasePostgrest()
    {
        this.Write("Api.csproj", Project);
        this.Write(Path.Combine("obj", "project.assets.json"), """{"libraries":{"Supabase.Postgrest.Extra/1.0.0":{}}}""");
        (await this.ReadAsync()).Should().Be(ProjectLookup.Found("Shop.Api", null));
    }

    [TestMethod]
    public async Task ReadAsync_ShouldReadNoVersion_GivenAssetsWithoutLibraries()
    {
        this.Write("Api.csproj", Project);
        this.Write(Path.Combine("obj", "project.assets.json"), "{}");
        (await this.ReadAsync()).Should().Be(ProjectLookup.Found("Shop.Api", null));
    }

    [TestMethod]
    public async Task ReadAsync_ShouldFail_GivenAProjectWithoutRootNamespace()
    {
        this.Write("Api.csproj", Project.Replace("<RootNamespace>Shop.Api</RootNamespace>", "<RootNamespace> </RootNamespace>"));
        (await this.ReadAsync()).Should().Be(ProjectLookup.Failed("Api.csproj has no RootNamespace."));
    }

    [TestMethod]
    public async Task ReadAsync_ShouldFailWithWhatMsBuildSays_GivenAProjectMsBuildCannotRead()
    {
        this.Write("Api.csproj", "<Project>");
        (await this.ReadAsync()).Problem.Should().StartWith("`dotnet msbuild Api.csproj` failed: ").And.Contain("Api.csproj");
    }

    [TestMethod]
    public void ReadAsync_ShouldComplete_GivenACallerThatBlocksOnItsContext()
    {
        this.Write("Api.csproj", Project);
        BlockingCaller.Completes(this.ReadAsync).Should().BeTrue("a tool's awaits must not capture the caller's synchronization context");
    }

    [TestMethod]
    public void ReadAsync_ShouldComplete_GivenACallerThatBlocksOnItsContextAndAProjectMsBuildCannotRead()
    {
        this.Write("Api.csproj", "<Project>");
        BlockingCaller.Completes(this.ReadAsync).Should().BeTrue("a tool's awaits must not capture the caller's synchronization context");
    }
}
