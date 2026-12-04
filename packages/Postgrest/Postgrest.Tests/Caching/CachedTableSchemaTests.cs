using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Requests;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Postgrest.Tests.Caching;

/// <summary>
///     The cache of a table is kept per schema: rows a read cached in one schema are never served for the same
///     table read in another schema.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class CachedTableSchemaTests
{
    private const string OneMovie = """[{"id":"7","name":"Dune"}]""";

    private WireMockServer server = null!;
    private Client client = null!;
    private IPostgrestCacheProvider cache = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.server.Given(Request.Create().UsingAnyMethod()).RespondWith(Response.Create().WithStatusCode(200)
            .WithHeader("Content-Type", "application/json").WithBody(OneMovie));
        this.client = new Client(this.server.Url!, new ClientOptions());
        this.cache = InMemoryCache();
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    private static IPostgrestCacheProvider InMemoryCache()
    {
        var store = new Dictionary<string, object>();
        var cache = Substitute.For<IPostgrestCacheProvider>();
        cache.When(provider => provider.SetItem(Arg.Any<string>(), Arg.Any<object>()))
            .Do(call => store[call.ArgAt<string>(0)] = call.ArgAt<object>(1));
        cache.GetItem<CachedModel<Movie>?>(Arg.Any<string>())
            .Returns(call => Task.FromResult(store.TryGetValue(call.ArgAt<string>(0), out var value)
                ? (CachedModel<Movie>?) value
                : null));
        return cache;
    }

    private static async Task Populated(CacheBackedRequest<Movie> request)
    {
        var populated = new TaskCompletionSource<bool>();
        request.RemoteModelsPopulated += _ => populated.TrySetResult(true);
        if (request.Response == null)
            await populated.Task;
    }

    [TestMethod]
    public async Task Get_ShouldMissTheCache_GivenTheSameTableCachedInAnotherSchema()
    {
        await Populated(await this.client.Table<Movie>(this.cache).Get());
        (await this.client.WithSchema("archive").Table<Movie>(this.cache).Get()).WasCacheHit
            .Should().BeFalse("rows cached for public.movie are not the rows of archive.movie");
    }

    [TestMethod]
    public async Task Get_ShouldHitTheCache_GivenTheSameTableCachedInTheSameSchema()
    {
        await Populated(await this.client.WithSchema("archive").Table<Movie>(this.cache).Get());
        (await this.client.WithSchema("archive").Table<Movie>(this.cache).Get()).WasCacheHit.Should().BeTrue();
    }
}
