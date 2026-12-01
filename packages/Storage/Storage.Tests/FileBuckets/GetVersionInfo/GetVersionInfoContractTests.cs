using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;
using Supabase.Storage.Exceptions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Storage.Tests.FileBuckets.GetVersionInfo;

/// <summary>
/// Contract tests for <c>GetVersionInfoAsync</c>: the request it sends to
/// <c>GET /object/info/{bucket}/{path}</c> and how the route's answers reach the caller.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class GetVersionInfoContractTests
{
    private const string Path = "/storage/v1/object/info/avatars/folder/avatar.png";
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
    public async Task GetVersionInfoAsync_ShouldGetTheVersionFromTheInfoRoute()
    {
        this.RespondWith(200, """{"id":"object-1","version":"v1&x=y"}""");
        var info = await this.client.From("avatars").GetVersionInfoAsync("folder/avatar.png", "v1&x=y");
        var request = this.server.LogEntries.Should().ContainSingle().Which.RequestMessage!;
        using (new AssertionScope())
        {
            info!.Version.Should().Be("v1&x=y");
            request.Query!["versionId"].Should().Equal(new[] { "v1&x=y" });
        }
    }

    [TestMethod]
    public async Task GetVersionInfoAsync_ShouldMapTheVersionFields_GivenAnArchivedVersion()
    {
        this.RespondWith(200, """{"id":"object-1","version":"version-1","archived_at":"2026-11-01T10:00:00Z","is_delete_marker":false,"is_versioned":true}""");
        var info = await this.client.From("avatars").GetVersionInfoAsync("folder/avatar.png", "version-1");
        using (new AssertionScope())
        {
            info!.ArchivedAt.Should().Be(new DateTimeOffset(2026, 11, 1, 10, 0, 0, TimeSpan.Zero));
            info.IsDeleteMarker.Should().BeFalse();
            info.IsVersioned.Should().BeTrue();
        }
    }

    [TestMethod]
    public async Task GetVersionInfoAsync_ShouldThrowNotFound_GivenUnknownVersion()
    {
        this.RespondWith(400, """{"statusCode":"404","error":"not_found","message":"Object not found","code":"NoSuchKey"}""");
        var act = () => this.client.From("avatars").GetVersionInfoAsync("folder/avatar.png", "unknown");
        var exception = (await act.Should().ThrowAsync<SupabaseStorageException>()).Which;
        using (new AssertionScope())
        {
            exception.StatusCode.Should().Be(404, "the statusCode the service puts in its body wins over the transport status");
            exception.Reason.Should().Be(FailureHint.Reason.NotFound);
        }
    }

    [TestMethod]
    public async Task GetVersionInfoAsync_ShouldCancel_GivenCancelledToken()
    {
        var act = () => this.client.From("avatars").GetVersionInfoAsync("folder/avatar.png", "version-1", new CancellationToken(true));
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    private void RespondWith(int statusCode, string body) =>
        this.server.Given(Request.Create().WithPath(Path).UsingGet())
            .RespondWith(Response.Create().WithStatusCode(statusCode).WithHeader("Content-Type", "application/json").WithBody(body));
}
