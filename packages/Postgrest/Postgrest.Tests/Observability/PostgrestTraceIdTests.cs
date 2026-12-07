using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Core.Http;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Postgrest.Tests.Observability;

/// <summary>
/// The exception of a failed Database request carries the trace id of the <c>traceparent</c> it was sent with, also when no
/// response arrived (client.observability.trace_origination, "Trace id on errors").
/// </summary>
[TestClass]
[TestCategory("Contract")]
[DoNotParallelize]
public class PostgrestTraceIdTests
{
    private const string TraceIdFormat = "^[0-9a-f]{32}$";

    private WireMockServer server = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        Activity.Current = null;
        this.server = WireMockServer.Start();
    }

    [TestCleanup]
    public void TestCleanup() => this.server.Stop();

    [TestMethod]
    public async Task Get_ShouldThrowWithTheSentTraceId_GivenTheServiceRejectsTheRequest()
    {
        this.RespondWith(Response.Create().WithStatusCode(400).WithBody("{\"message\":\"bad request\"}"));
        var failure = await FailureOf<PostgrestException>(this.Client());
        failure.TraceId.Should().Be(this.SentTraceId(), "the error names the trace of the request that failed");
    }

    [TestMethod]
    public async Task Get_ShouldThrowWithTheSentTraceId_GivenTheBodyCannotBeRead()
    {
        this.RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "text/html").WithBody("<html>proxy</html>"));
        var failure = await FailureOf<PostgrestException>(this.Client());
        failure.TraceId.Should().Be(this.SentTraceId(), "a reply the SDK cannot read fails the request too");
    }

    [TestMethod]
    public async Task Get_ShouldThrowATimeoutWithTheSentTraceId_GivenTheRequestTimedOut()
    {
        this.RespondWith(Response.Create().WithStatusCode(200).WithBody("[]").WithDelay(TimeSpan.FromSeconds(1)));
        var failure = await FailureOf<TaskCanceledException>(this.Client(new ClientOptions { Timeout = TimeSpan.FromMilliseconds(100) }));
        failure.GetTraceId().Should().MatchRegex(TraceIdFormat, "a request that timed out got no response and still names its trace");
    }

    [TestMethod]
    public async Task Get_ShouldThrowWithATraceId_GivenNoResponseArrived()
    {
        var url = this.server.Url!;
        this.server.Stop();
        var failure = await FailureOf<HttpRequestException>(new Client(url));
        failure.GetTraceId().Should().MatchRegex(TraceIdFormat, "the transport failure Database lets through still names the request's trace");
    }

    [TestMethod]
    public async Task Get_ShouldThrowWithoutATraceId_GivenTheRequestCarriedNoTraceParent()
    {
        this.RespondWith(Response.Create().WithStatusCode(400).WithBody("{\"message\":\"bad request\"}"));
        var failure = await FailureOf<PostgrestException>(this.Client(new ClientOptions { TracePropagation = TracePropagation.ForwardOnly }));
        failure.TraceId.Should().BeNull("a request sent without a traceparent has no trace id to report");
    }

    private Client Client(ClientOptions? options = null) => new(this.server.Url!, options ?? new ClientOptions());

    private void RespondWith(IResponseBuilder response) => this.server.Given(Request.Create().UsingAnyMethod()).RespondWith(response);

    private string SentTraceId() => this.server.LogEntries.Single().RequestMessage!.Headers!["traceparent"].Single().Split('-')[1];

    private static async Task<TException> FailureOf<TException>(Client client) where TException : Exception
    {
        var call = () => client.Table<Todo>().Get(CancellationToken.None);
        return (await call.Should().ThrowAsync<TException>()).Which;
    }
}
