using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Storage.Tests.FileBuckets.RemoveVersion;

/// <summary>
/// Contract tests for <c>RemoveVersionAsync</c>: the request it sends to <c>DELETE /object/{bucket}</c>
/// and how the route's answers reach the caller.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class RemoveVersionContractTests
{
    private const string Path = "/storage/v1/object/avatars";
    private WireMockServer server = null!;
    private Client client = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        this.server = WireMockServer.Start();
        this.client = new Client($"{this.server.Url}/storage/v1", new Dictionary<string, string> { { "Authorization", "Bearer service-role-key" } });
    }

    [TestCleanup]
    public void TestCleanup() => this.server.Stop();

    [TestMethod]
    public async Task RemoveVersionAsync_ShouldSendThePathAndVersionAsOnePrefix()
    {
        this.RespondWith("""[{"name":"folder/avatar.png","version":"version-1"}]""");
        var removed = await this.client.From("avatars").RemoveVersionAsync("folder/avatar.png", "version-1");
        var request = this.server.LogEntries.Should().ContainSingle().Which.RequestMessage!;
        using (new AssertionScope())
        {
            request.Body.Should().Be("""{"prefixes":[{"path":"folder/avatar.png","versionId":"version-1"}]}""");
            removed!.Version.Should().Be("version-1");
        }
    }

    [TestMethod]
    public async Task RemoveVersionAsync_ShouldReturnNull_GivenNothingRemoved()
    {
        this.RespondWith("[]");
        var removed = await this.client.From("avatars").RemoveVersionAsync("folder/avatar.png", "unknown");
        removed.Should().BeNull("the service answers an unknown version with an empty list");
    }

    [TestMethod]
    public async Task RemoveVersionAsync_ShouldCancel_GivenCancelledToken()
    {
        var act = () => this.client.From("avatars").RemoveVersionAsync("folder/avatar.png", "version-1", new CancellationToken(true));
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    private void RespondWith(string body) =>
        this.server.Given(Request.Create().WithPath(Path).UsingDelete())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody(body));
}
