using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Core.Http;
using Supabase.Functions;
using Supabase.Functions.Exceptions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Functions.Tests;

/// <summary>
/// The exception of a failed Edge Function invocation carries the trace id of the <c>traceparent</c> it was sent with, also
/// when no response arrived (client.observability.trace_origination, "Trace id on errors").
/// </summary>
[TestClass]
[TestCategory("Contract")]
[DoNotParallelize]
public class FunctionsTraceIdTests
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
    public async Task Invoke_ShouldThrowWithTheSentTraceId_GivenTheFunctionFails()
    {
        this.RespondWith(Response.Create().WithStatusCode(500).WithBody("boom"));
        (await FailureOf<FunctionsException>(this.Client())).TraceId.Should().Be(this.SentTraceId(), "the error names the trace of the request that failed");
    }

    [TestMethod]
    public async Task Invoke_ShouldThrowATimeoutWithATraceId_GivenTheRequestTimedOut()
    {
        this.RespondWith(Response.Create().WithStatusCode(200).WithBody("{}").WithDelay(TimeSpan.FromSeconds(1)));
        var failure = await FailureOf<TaskCanceledException>(this.Client(), new Client.InvokeFunctionOptions { HttpTimeout = TimeSpan.FromMilliseconds(100) });
        failure.GetTraceId().Should().MatchRegex(TraceIdFormat, "a request that timed out got no response and still names its trace");
    }

    [TestMethod]
    public async Task Invoke_ShouldThrowWithATraceId_GivenNoResponseArrived()
    {
        var url = this.server.Url!;
        this.server.Stop();
        (await FailureOf<HttpRequestException>(new Client(url))).GetTraceId().Should().MatchRegex(TraceIdFormat,
            "the transport failure Edge Functions lets through still names the request's trace");
    }

    [TestMethod]
    public async Task Invoke_ShouldThrowWithoutATraceId_GivenTheRequestCarriedNoTraceParent()
    {
        this.RespondWith(Response.Create().WithStatusCode(500).WithBody("boom"));
        (await FailureOf<FunctionsException>(this.Client(TracePropagation.ForwardOnly))).TraceId.Should().BeNull(
            "a request sent without a traceparent has no trace id to report");
    }

    private Client Client(TracePropagation propagation = TracePropagation.Enabled) =>
        new(this.server.Url!, options: new ClientOptions { TracePropagation = propagation });

    private void RespondWith(IResponseBuilder response) => this.server.Given(Request.Create().UsingAnyMethod()).RespondWith(response);

    private string SentTraceId() => this.server.LogEntries.Single().RequestMessage!.Headers!["traceparent"].Single().Split('-')[1];

    private static async Task<TException> FailureOf<TException>(Client client, Client.InvokeFunctionOptions? options = null) where TException : Exception
    {
        var call = () => client.Invoke("hello", options: options);
        return (await call.Should().ThrowAsync<TException>()).Which;
    }
}
