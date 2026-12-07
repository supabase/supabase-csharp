using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Realtime.Tests.Support;
using Supabase.Core.Http;
using Supabase.Realtime;
using Supabase.Realtime.Exceptions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Realtime.Tests.HttpSend;

/// <summary>
///     A broadcast over HTTP carries the trace context of the current <see cref="Activity" />, or one the SDK originates, unless
///     <see cref="ClientOptions.TracePropagation" /> turns it off (client.observability.trace_propagation,
///     client.observability.trace_origination), and is sent once whatever the server answers (realtime.channel.broadcast_http).
/// </summary>
[TestClass]
[TestCategory("Contract")]
[DoNotParallelize]
public class HttpSendTraceContextTests
{
    private const string SourceName = "Realtime.Tests.HttpSendTraceContext";
    private const string TraceParent = "traceparent";
    private const int ServiceUnavailable = 503;

    private static readonly ActivitySource Source = new(SourceName);

    private readonly List<string> sentTraceParents = new();
    private WireMockServer server = null!;
    private ActivityListener listener = null!;
    private HttpClient recordingClient = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        this.server = WireMockServer.Start();
        this.server.Given(Request.Create().UsingPost()).RespondWith(Response.Create().WithStatusCode(202));
        this.listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded
        };
        ActivitySource.AddActivityListener(this.listener);
        this.recordingClient = new HttpClient(new SentTraceParentRecorder(this.sentTraceParents, new HttpClientHandler()));
    }

    [TestCleanup]
    public void TestCleanup()
    {
        this.recordingClient.Dispose();
        this.listener.Dispose();
        this.server.Dispose();
    }

    [TestMethod]
    public void ClientOptions_ShouldEnableTracePropagation_GivenNoChoice() =>
        new ClientOptions().TracePropagation.Should().Be(TracePropagation.Enabled, "propagation is on unless the caller opts out");

    [TestMethod]
    public async Task HttpSendAsync_ShouldSendTheActiveTraceContext()
    {
        using var activity = Source.StartActivity("operation")!;
        await this.Channel(TracePropagation.Enabled).HttpSendAsync("cursor", new { x = 1 });
        this.SentTraceParents().Should().Equal([activity.Id], "the broadcast carries the active operation's trace context");
    }

    [TestMethod]
    public async Task HttpSendAsync_ShouldOriginateATraceContext_GivenNoActiveTrace()
    {
        await this.Channel(TracePropagation.Enabled).HttpSendAsync("cursor", new { x = 1 });
        this.SentTraceParents().Should().ContainSingle().Which.Should().MatchRegex("^00-[0-9a-f]{32}-[0-9a-f]{16}-00$",
            "without an active trace the SDK originates an unsampled traceparent, so the Supabase logs still carry a trace id");
    }

    [TestMethod]
    public async Task HttpSendAsync_ShouldSendNoTraceContext_GivenPropagationDisabled()
    {
        using var activity = Source.StartActivity("operation")!;
        await this.Channel(TracePropagation.Disabled).HttpSendAsync("cursor", new { x = 1 });
        this.SentTraceParents().Should().BeEmpty("Disabled means the SDK injects nothing itself");
    }

    [TestMethod]
    public async Task HttpSendAsync_ShouldSendOnceAndThrowWithTheTraceId_GivenATransientFailure()
    {
        this.server.ResetMappings();
        this.server.Given(Request.Create().UsingPost()).RespondWith(Response.Create().WithStatusCode(ServiceUnavailable));
        var act = () => this.Channel(TracePropagation.Enabled).HttpSendAsync("cursor", new { x = 1 });
        var exception = (await act.Should().ThrowAsync<RealtimeException>("a rejection surfaces as the SDK exception")).Which;
        using (new AssertionScope())
        {
            this.server.LogEntries.Should().ContainSingle("a replay can deliver the broadcast to subscribers twice");
            exception.StatusCode.Should().Be(ServiceUnavailable, "the caller must see the status the server answered");
            exception.GetTraceId().Should().Be(this.SentTraceParents().Single().Split('-')[1], "the trace id finds the failed broadcast in the Supabase logs");
        }
    }

    private RealtimeChannel Channel(TracePropagation propagation) =>
        new(new RealtimeSocket($"{this.server.Url!.Replace("http", "ws")}/realtime/v1", new ClientOptions { HttpClient = this.recordingClient, TracePropagation = propagation }), "realtime:room",
            Wire.PublicOptions());

    private IReadOnlyList<string> SentTraceParents() => this.sentTraceParents;

    private sealed class SentTraceParentRecorder(List<string> sink, HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            sink.AddRange(request.Headers.TryGetValues(TraceParent, out var values) ? values : []);
            return base.SendAsync(request, cancellationToken);
        }
    }
}
