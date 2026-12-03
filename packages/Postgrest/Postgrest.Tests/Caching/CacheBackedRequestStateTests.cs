using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Postgrest.Tests.Caching;

/// <summary>
///     What a cache-backed read reports about itself once the remote answer is in, and that a failing cache never
///     fails the read.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class CacheBackedRequestStateTests
{
    private const string OneMovie = """[{"id":"7","name":"Dune"}]""";

    private WireMockServer server = null!;
    private Client client = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.server.Given(Request.Create().UsingAnyMethod()).RespondWith(Response.Create().WithStatusCode(200)
            .WithHeader("Content-Type", "application/json").WithBody(OneMovie));
        this.client = new Client(this.server.Url!, new ClientOptions());
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    public async Task Get_ShouldServeTheCachedModels_GivenACacheHit()
    {
        var cachedAt = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var cache = Substitute.For<IPostgrestCacheProvider>();
        cache.GetItem<CachedModel<Movie>?>(Arg.Any<string>()).Returns(Task.FromResult<CachedModel<Movie>?>(
            new CachedModel<Movie> { Models = [new Movie { Name = "Dune" }], CachedAt = cachedAt }));

        var request = await this.client.Table<Movie>(cache).Get();

        request.WasCacheHit.Should().BeTrue();
        request.Models.Should().ContainSingle().Which.Name.Should().Be("Dune");
        request.CacheTime.Should().Be(cachedAt);
    }

    [TestMethod]
    public async Task Get_ShouldReportTheRemoteAnswerAsCached_GivenACacheMiss()
    {
        var cache = Substitute.For<IPostgrestCacheProvider>();
        cache.GetItem<CachedModel<Movie>?>(Arg.Any<string>()).Returns(Task.FromResult<CachedModel<Movie>?>(null));
        var request = await this.client.Table<Movie>(cache).Get();
        var populated = new TaskCompletionSource<bool>();
        request.RemoteModelsPopulated += _ => populated.TrySetResult(true);
        if (request.Response == null)
            await populated.Task;

        request.WasResponseCached.Should().BeTrue("the remote answer was written to the cache");
        request.Response!.Models.Should().ContainSingle().Which.Name.Should().Be("Dune");
        request.WasCacheHit.Should().BeFalse();
    }

    [TestMethod]
    public async Task Get_ShouldNotFail_GivenACacheThatThrowsOnRead()
    {
        var cache = Substitute.For<IPostgrestCacheProvider>();
        cache.GetItem<CachedModel<Movie>?>(Arg.Any<string>()).Returns<Task<CachedModel<Movie>?>>(_ => throw new InvalidOperationException("cache is down"));

        var request = await this.client.Table<Movie>(cache).Get();

        request.WasCacheHit.Should().BeFalse("a cache that cannot be read is a miss");
        request.Models.Should().BeEmpty();
    }
}
