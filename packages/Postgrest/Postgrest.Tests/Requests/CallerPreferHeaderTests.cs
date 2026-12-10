using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.Requests;

/// <summary>
///     The <c>Prefer</c> header a request carries when the caller sets one in <see cref="ClientOptions.Headers" /> or
///     <see cref="Client.GetHeaders" />: one header whose value lists the caller's preferences first, then the ones the
///     operation sets, as supabase-js does. A function call that asks for a count replaces the caller's preferences,
///     as supabase-js's rpc does.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class CallerPreferHeaderTests
{
    private const string Timezone = "timezone=Asia/Tokyo";

    private WireMockServer server = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.server.Given(Request.Create().UsingAnyMethod())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json")
                .WithHeader("Content-Range", "0-0/1").WithBody("""[{"id":1,"name":"walk the dog"}]"""));
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    public async Task Get_ShouldSendTheCallerPreferencesFirst_GivenClientOptionsHeaders()
    {
        await this.ClientPreferring(Timezone).Table<Todo>().Get();
        this.SentPreferHeaders().Should().Equal($"{Timezone},count=estimated");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheCallerPreferencesFirst_GivenGetHeaders()
    {
        await this.ClientWithGetHeadersPreferring(Timezone).Table<Todo>().Get();
        this.SentPreferHeaders().Should().Equal($"{Timezone},count=estimated");
    }

    [TestMethod]
    public async Task Get_ShouldSendOnePreferHeader_GivenACallerHeaderNameInLowerCase()
    {
        await this.ClientWith("prefer", Timezone).Table<Todo>().Get();
        this.SentPreferHeaders().Should().Equal([$"{Timezone},count=estimated"], "header names are case-insensitive, so the caller's and the operation's preferences share one header");
    }

    [TestMethod]
    public async Task Get_ShouldSendClientOptionsPreferencesBeforeGetHeadersOnes_GivenBoth()
    {
        var client = this.ClientPreferring(Timezone);
        client.GetHeaders = () => new Dictionary<string, string> { { "Prefer", "count=exact" } };
        await client.Table<Todo>().Get();
        this.SentPreferHeaders().Should().Equal($"{Timezone},count=exact,count=estimated");
    }

    [TestMethod]
    public async Task Get_ShouldKeepTheCallerCountFirst_GivenItConflictsWithTheOperationCount()
    {
        await this.ClientPreferring("count=exact").Table<Todo>().Get();
        this.SentPreferHeaders().Should().Equal(["count=exact,count=estimated"], "PostgREST honors the first of repeated preferences, so the caller's wins as in supabase-js");
    }

    [TestMethod]
    public async Task Get_ShouldSendARepeatedPreferenceOnce_GivenTheCallerAndTheOperationSendTheSame()
    {
        await this.ClientPreferring("count=estimated").Table<Todo>().Get();
        this.SentPreferHeaders().Should().Equal("count=estimated");
    }

    [TestMethod]
    public async Task Get_ShouldSendEachCallerPreference_GivenSeveralInOneValue()
    {
        await this.ClientPreferring($"{Timezone}, handling=lenient").Table<Todo>().Get();
        this.SentPreferHeaders().Should().Equal($"{Timezone},handling=lenient,count=estimated");
    }

    [TestMethod]
    public async Task Get_ShouldSkipEmptyCallerPreferences_GivenAStrayComma()
    {
        await this.ClientPreferring($"{Timezone},").Table<Todo>().Get();
        this.SentPreferHeaders().Should().Equal($"{Timezone},count=estimated");
    }

    [TestMethod]
    public async Task Count_ShouldSendTheCallerPreferencesFirst()
    {
        await this.ClientPreferring(Timezone).Table<Todo>().Count(CountType.Exact);
        this.SentPreferHeaders().Should().Equal($"{Timezone},count=exact");
    }

    [TestMethod]
    public async Task Single_ShouldSendTheCallerPreferences()
    {
        await this.ClientWith("prefer", Timezone).Table<Todo>().Single();
        this.SentPreferHeaders().Should().Equal(Timezone);
    }

    [TestMethod]
    public async Task Insert_ShouldSendTheCallerPreferencesFirst()
    {
        await this.ClientPreferring(Timezone).Table<Todo>().Insert(new Todo { Name = "walk the dog" });
        this.SentPreferHeaders().Should().Equal($"{Timezone},return=representation");
    }

    [TestMethod]
    public async Task Upsert_ShouldSendTheCallerPreferencesFirst()
    {
        await this.ClientPreferring(Timezone).Table<Todo>().Upsert(new Todo { Name = "walk the dog" });
        this.SentPreferHeaders().Should().Equal($"{Timezone},resolution=merge-duplicates,return=representation");
    }

    [TestMethod]
    public async Task Update_ShouldSendTheCallerPreferencesFirst()
    {
        await this.ClientPreferring(Timezone).Table<Todo>().Where(todo => todo.Id == 1).Set(todo => todo.Name!, "walk the cat").Update();
        this.SentPreferHeaders().Should().Equal($"{Timezone},return=representation");
    }

    [TestMethod]
    public async Task Delete_ShouldAppendTheLimitAndRollbackAfterTheCallerPreferences_GivenMaxAffectedAndDryRun()
    {
        await this.ClientWith("prefer", Timezone).Table<Todo>().Filter("done", Operator.Equals, "true").MaxAffected(2).DryRun().Delete();
        this.SentPreferHeaders().Should().Equal($"{Timezone},return=representation,handling=strict,max-affected=2,tx=rollback");
    }

    [TestMethod]
    public async Task GetCsvAsync_ShouldSendTheCallerPreferences_GivenGetHeaders()
    {
        await this.ClientWithGetHeadersPreferring(Timezone).Table<Todo>().GetCsvAsync();
        this.SentPreferHeaders().Should().Equal(Timezone);
    }

    [TestMethod]
    public async Task Rpc_ShouldSendClientOptionsPreferencesBeforeGetHeadersOnes_GivenBoth()
    {
        var client = this.ClientPreferring(Timezone);
        client.GetHeaders = () => new Dictionary<string, string> { { "prefer", "handling=lenient" } };
        await client.Rpc("list_todos");
        this.SentPreferHeaders().Should().Equal($"{Timezone},handling=lenient");
    }

    [TestMethod]
    public async Task Rpc_ShouldSendTheCallerPreferenceOnce_GivenBothSourcesRepeatIt()
    {
        var client = this.ClientPreferring(Timezone);
        client.GetHeaders = () => new Dictionary<string, string> { { "Prefer", Timezone } };
        await client.Rpc("list_todos");
        this.SentPreferHeaders().Should().Equal(Timezone);
    }

    [TestMethod]
    public async Task CallFunctionGet_ShouldReplaceTheCallerPreferencesWithTheCount()
    {
        await this.ClientWith("prefer", Timezone).CallFunction<Todo>("list_todos").Get(countType: CountType.Exact);
        this.SentPreferHeaders().Should().Equal(["count=exact"], "supabase-js's rpc sets the count preference over the caller's Prefer header");
    }

    [TestMethod]
    public async Task CallFunctionCount_ShouldReplaceTheCallerPreferencesWithTheCount_GivenGetHeaders()
    {
        await this.ClientWithGetHeadersPreferring(Timezone).CallFunction<Todo>("list_todos").Count(CountType.Exact);
        this.SentPreferHeaders().Should().Equal("count=exact");
    }

    [TestMethod]
    public async Task CallFunctionSingle_ShouldSendTheCallerPreferences()
    {
        await this.ClientWith("prefer", Timezone).CallFunction<Todo>("list_todos").Single();
        this.SentPreferHeaders().Should().Equal(Timezone);
    }

    private Client ClientPreferring(string preferences) => this.ClientWith("Prefer", preferences);

    private Client ClientWith(string name, string preferences) =>
        new(this.server.Url!, new ClientOptions { Headers = new Dictionary<string, string> { { name, preferences } } });

    private Client ClientWithGetHeadersPreferring(string preferences) =>
        new(this.server.Url!, new ClientOptions()) { GetHeaders = () => new Dictionary<string, string> { { "Prefer", preferences } } };

    private IEnumerable<string> SentPreferHeaders() =>
        this.server.LogEntries.Should().ContainSingle().Which.RequestMessage!.Headers!
            .Where(header => string.Equals(header.Key, "Prefer", StringComparison.OrdinalIgnoreCase))
            .SelectMany(header => header.Value);
}
