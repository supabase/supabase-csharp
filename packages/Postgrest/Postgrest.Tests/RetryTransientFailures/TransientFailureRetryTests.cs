using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using Supabase.TestSupport;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using WireMock.Types;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.RetryTransientFailures;

/// <summary>
///     Which requests the default retry rule sends again (database.configuration.auto_retry): a <c>GET</c> or
///     <c>HEAD</c> after a network failure or a 503 or 520, at most four attempts in all, each retry counted in
///     <c>X-Retry-Count</c>. Writes and every other status are sent once.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class TransientFailureRetryTests
{
    private const int MaxAttempts = 4;
    private const string RetryCountHeader = "X-Retry-Count";
    private const string Rows = "[{\"id\":1,\"name\":\"walk the dog\"}]";

    private readonly FakeTimeProvider clock = new();
    private readonly LogCapture logs = new();
    private WireMockServer server = null!;
    private ScheduledRetries retries = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.retries = new ScheduledRetries(this.clock, this.logs);
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    [DataRow(503)]
    [DataRow(520)]
    public async Task Get_ShouldRetryUntilSuccess_GivenTransientStatus(int status)
    {
        this.RespondWithStatusThenRows(status);
        var get = this.Client().Table<Todo>().Get();
        await this.retries.RunUntilCompleted(get);
        (await get).Models.Should().ContainSingle("the spec retries 503 and 520 as transient")
            .Which.Name.Should().Be("walk the dog");
    }

    [TestMethod]
    public async Task Count_ShouldRetryUntilSuccess_GivenServiceUnavailable()
    {
        this.server.Given(Request.Create().WithPath("/todos").UsingHead()).InScenario("count").WillSetStateTo("retried")
            .RespondWith(Response.Create().WithStatusCode(503));
        this.server.Given(Request.Create().WithPath("/todos").UsingHead()).InScenario("count").WhenStateIs("retried")
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Range", "0-0/7"));
        var count = this.Client().Table<Todo>().Count(CountType.Exact);
        await this.retries.RunUntilCompleted(count);
        (await count).Should().Be(7, "a HEAD is a read, and the spec retries reads");
    }

    [TestMethod]
    [DataRow(408)]
    [DataRow(429)]
    [DataRow(500)]
    [DataRow(502)]
    [DataRow(504)]
    public async Task Get_ShouldSendOnce_GivenNonTransientStatus(int status)
    {
        this.server.Given(Request.Create().UsingGet()).RespondWith(Response.Create().WithStatusCode(status));
        var act = () => this.Client().Table<Todo>().Get();
        await act.Should().ThrowAsync<PostgrestException>();
        this.server.LogEntries.Should().ContainSingle("every status but 503 and 520 is the database's answer, returned as it is");
    }

    [TestMethod]
    public async Task Get_ShouldThrowTheLastAnswer_GivenServiceStaysUnavailable()
    {
        this.server.Given(Request.Create().UsingGet()).RespondWith(Response.Create().WithStatusCode(503));
        var get = this.Client().Table<Todo>().Get();
        var act = () => this.retries.RunUntilCompleted(get);
        (await act.Should().ThrowAsync<PostgrestException>()).Which.StatusCode.Should().Be(503, "the last attempt's answer is the outcome");
        this.server.LogEntries.Should().HaveCount(MaxAttempts, "a request gets at most four attempts, the first included");
    }

    [TestMethod]
    public async Task Get_ShouldCountEachRetryInAHeader()
    {
        this.server.Given(Request.Create().UsingGet()).RespondWith(Response.Create().WithStatusCode(503));
        var get = this.Client().Table<Todo>().Get();
        var act = () => this.retries.RunUntilCompleted(get);
        await act.Should().ThrowAsync<PostgrestException>();
        this.server.LogEntries.Select(entry => RetryCountOf(entry.RequestMessage!.Headers))
            .Should().Equal([null, "1", "2", "3"], "the n-th retry carries X-Retry-Count: n and the first attempt none");
    }

    [TestMethod]
    public async Task Get_ShouldRetryUntilSuccess_GivenANetworkFailure()
    {
        this.RespondWithRows();
        var get = this.Client(new HttpClient(new FirstAttemptFails(() => new HttpRequestException("connection reset")))).Table<Todo>().Get();
        await this.retries.RunUntilCompleted(get);
        (await get).Models.Should().ContainSingle("a network failure before any response is transient");
    }

    [TestMethod]
    public async Task Get_ShouldRetryUntilSuccess_GivenATimedOutAttempt()
    {
        this.RespondWithRows();
        var get = this.Client(new HttpClient(new FirstAttemptFails(() => new TaskCanceledException("HttpClient.Timeout elapsed")))).Table<Todo>().Get();
        await this.retries.RunUntilCompleted(get);
        (await get).Models.Should().ContainSingle("the timeout of a single attempt is a network failure, not the caller's cancellation");
    }

    [TestMethod]
    [DataRow("POST")]
    [DataRow("PATCH")]
    [DataRow("DELETE")]
    public async Task Write_ShouldBeSentOnce_GivenServiceUnavailable(string method)
    {
        this.server.Given(Request.Create().UsingAnyMethod()).RespondWith(Response.Create().WithStatusCode(503));
        var act = () => Write(this.Client().Table<Todo>(), method);
        await act.Should().ThrowAsync<PostgrestException>();
        this.server.LogEntries.Should().ContainSingle("a write can take effect twice and PostgREST takes no idempotency key");
    }

    [TestMethod]
    public async Task Insert_ShouldBeSentOnce_GivenANetworkFailure()
    {
        this.server.Given(Request.Create().UsingPost()).RespondWith(Response.Create().WithStatusCode(201).WithBody("[]"));
        var client = this.Client(new HttpClient(new FirstAttemptFails(() => new HttpRequestException("connection reset"))));
        var act = () => client.Table<Todo>().Insert(new Todo { Name = "walk the dog" });
        await act.Should().ThrowAsync<HttpRequestException>();
        this.server.LogEntries.Should().ContainSingle("the server may have written the row before the connection dropped");
    }

    [TestMethod]
    public async Task Rpc_ShouldBeSentOnce_GivenServiceUnavailable()
    {
        this.server.Given(Request.Create().UsingPost()).RespondWith(Response.Create().WithStatusCode(503));
        var act = () => this.Client().Rpc("get_status", null);
        await act.Should().ThrowAsync<PostgrestException>();
        this.server.LogEntries.Should().ContainSingle("the method decides, and a function call sent as POST is not retried");
    }

    [TestMethod]
    public async Task Single_ShouldNotRetry_GivenAnUndecodableBody()
    {
        this.server.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "text/html").WithBody("<html>proxy</html>"));
        var act = () => this.Client().Table<Todo>().Single();
        await act.Should().ThrowAsync<PostgrestException>();
        this.server.LogEntries.Should().ContainSingle("only the send is retried, never the decoding of an answer");
    }

    [TestMethod]
    public async Task Get_ShouldNotRetry_GivenTheAccessTokenCallbackFails()
    {
        var calls = 0;
        var options = this.Options();
        options.RetrieveAccessToken = _ =>
        {
            calls++;
            throw new InvalidOperationException("no session");
        };
        var act = () => new Client(this.server.Url!, options).Table<Todo>().Get();
        await act.Should().ThrowAsync<InvalidOperationException>();
        calls.Should().Be(1, "an error from caller-supplied code is not a network failure and propagates unchanged");
    }

    private Client Client(HttpClient? httpClient = null)
    {
        var options = this.Options();
        options.HttpClient = httpClient;
        return new Client(this.server.Url!, options);
    }

    private ClientOptions Options() => new() { TimeProvider = this.clock, Logger = this.logs.Logger };

    private void RespondWithStatusThenRows(int status)
    {
        this.server.Given(Request.Create().WithPath("/todos").UsingGet()).InScenario("retry").WillSetStateTo("retried")
            .RespondWith(Response.Create().WithStatusCode(status));
        this.server.Given(Request.Create().WithPath("/todos").UsingGet()).InScenario("retry").WhenStateIs("retried")
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody(Rows));
    }

    private static Task Write(Supabase.Postgrest.Interfaces.IPostgrestTable<Todo> table, string method) =>
        method switch
        {
            "POST" => table.Insert(new Todo { Name = "walk the dog" }),
            "PATCH" => table.Filter("id", Operator.Equals, "1").Set(todo => todo.Name!, "walk the cat").Update(),
            _ => table.Filter("id", Operator.Equals, "1").Delete()
        };

    private static string? RetryCountOf(IDictionary<string, WireMockList<string>>? headers) =>
        headers?.FirstOrDefault(header => string.Equals(header.Key, RetryCountHeader, StringComparison.OrdinalIgnoreCase)).Value?.FirstOrDefault();

    private void RespondWithRows() =>
        this.server.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody(Rows));

    private sealed class FirstAttemptFails(Func<Exception> failure) : DelegatingHandler(new HttpClientHandler())
    {
        private int attempts;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            if (Interlocked.Increment(ref this.attempts) > 1)
                return response;

            response.Dispose();
            throw failure();
        }
    }
}
