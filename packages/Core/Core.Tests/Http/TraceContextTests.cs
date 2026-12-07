using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Supabase.Core.Http;

namespace Core.Tests.Http;

/// <summary>
/// The current <see cref="Activity"/> travels with every request the SDK sends as W3C trace context, on every runtime and
/// whatever propagator the app configured, and without one the SDK originates an unsampled trace, unless the caller turned
/// propagation off or already set the header (client.observability.trace_propagation).
/// </summary>
[TestClass]
[TestCategory("Unit")]
[DoNotParallelize]
public class TraceContextTests
{
    private const string SourceName = "Core.Tests.TraceContext";

    private static readonly ActivitySource Source = new(SourceName);

    private ActivityListener listener = null!;

    [TestInitialize]
    public void StartListening()
    {
        this.listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded
        };
        ActivitySource.AddActivityListener(this.listener);
    }

    [TestCleanup]
    public void StopListening() => this.listener.Dispose();

    private static async Task<HttpRequestMessage> SentThrough(TracePropagation propagation, Func<HttpRequestMessage>? request = null)
    {
        var handler = new CapturingHandler();
        using var client = new HttpClient(handler);
        (await RetryExecutor.SendAsync(client, request ?? (() => new HttpRequestMessage(HttpMethod.Get, "http://localhost/")),
            new RetryOptions(), propagation, null, TimeProvider.System, CancellationToken.None)).Dispose();
        return handler.Sent!;
    }

    [TestMethod]
    public async Task SendAsync_ShouldSendTheCurrentTraceContext_GivenPropagationEnabled()
    {
        using var activity = Source.StartActivity("operation")!;
        var sent = await SentThrough(TracePropagation.Enabled);
        sent.Headers.GetValues("traceparent").Should().ContainSingle().Which.Should().Be(activity.Id,
            "the request carries the W3C trace context of the active operation");
    }

    [TestMethod]
    public async Task SendAsync_ShouldSendTraceStateAndBaggage_GivenTheActivityCarriesThem()
    {
        using var activity = Source.StartActivity("operation")!;
        activity.TraceStateString = "vendor=value";
        activity.AddBaggage("tenant", "acme");
        var sent = await SentThrough(TracePropagation.Enabled);
        using (new AssertionScope())
        {
            sent.Headers.GetValues("tracestate").Should().ContainSingle().Which.Should().Be("vendor=value");
            sent.Headers.GetValues("baggage").Should().ContainSingle().Which.Should().Be("tenant = acme");
        }
    }

    [TestMethod]
    public async Task SendAsync_ShouldSendNoTraceContext_GivenPropagationDisabled()
    {
        using var activity = Source.StartActivity("operation")!;
        (await SentThrough(TracePropagation.Disabled)).Headers.Contains("traceparent").Should().BeFalse(
            "Disabled means the SDK injects nothing itself");
    }

    [TestMethod]
    public async Task SendAsync_ShouldOriginateAnUnsampledTraceParent_GivenNoActivity()
    {
        Activity.Current = null;
        var sent = await SentThrough(TracePropagation.Enabled);
        sent.Headers.GetValues("traceparent").Should().ContainSingle().Which.Should().MatchRegex("^00-[0-9a-f]{32}-[0-9a-f]{16}-00$",
            "without an active operation the SDK starts a trace that nothing downstream records");
    }

    [TestMethod]
    public async Task SendAsync_ShouldOriginateANewTracePerCall_GivenNoActivity()
    {
        Activity.Current = null;
        var first = (await SentThrough(TracePropagation.Enabled)).Headers.GetValues("traceparent").Single();
        var second = (await SentThrough(TracePropagation.Enabled)).Headers.GetValues("traceparent").Single();
        TraceIdOf(first).Should().NotBe(TraceIdOf(second), "each call is its own trace");
    }

    [TestMethod]
    public async Task SendAsync_ShouldShareTheTraceAcrossRetries_GivenNoActivity()
    {
        Activity.Current = null;
        var handler = new CapturingHandler(HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK);
        using var client = new HttpClient(handler);
        var options = new RetryOptions { MaxRetries = 1, BaseDelay = TimeSpan.Zero, MaxDelay = TimeSpan.Zero };
        (await RetryExecutor.SendAsync(client, () => new HttpRequestMessage(HttpMethod.Get, "http://localhost/"),
            options, TracePropagation.Enabled, null, TimeProvider.System, CancellationToken.None)).Dispose();

        var attempts = handler.Received.Select(request => request.Headers.GetValues("traceparent").Single()).ToList();
        using (new AssertionScope())
        {
            attempts.Should().HaveCount(2);
            TraceIdOf(attempts[0]).Should().Be(TraceIdOf(attempts[1]), "the attempts belong to one call");
            SpanIdOf(attempts[0]).Should().NotBe(SpanIdOf(attempts[1]), "each attempt is its own request");
        }
    }

    [TestMethod]
    public async Task SendAsync_ShouldKeepTheCallersTraceParentUnchanged_GivenNoActivity()
    {
        const string callerTraceParent = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01";
        Activity.Current = null;
        var sent = await SentThrough(TracePropagation.Enabled, () =>
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "http://localhost/");
            request.Headers.Add("traceparent", callerTraceParent);
            return request;
        });
        sent.Headers.GetValues("traceparent").Should().ContainSingle().Which.Should().Be(callerTraceParent,
            "an existing trace is forwarded as is, flags included");
    }

    [TestMethod]
    public async Task SendAsync_ShouldKeepTheActivitysFlags_GivenASampledActivity()
    {
        using var activity = Source.StartActivity("operation")!;
        var sent = await SentThrough(TracePropagation.Enabled);
        sent.Headers.GetValues("traceparent").Single().Should().EndWith("-01", "a trace that already exists keeps its sampling decision");
    }

    [TestMethod]
    public async Task SendAsync_ShouldSendNoTraceContext_GivenForwardOnlyAndNoActivity()
    {
        Activity.Current = null;
        (await SentThrough(TracePropagation.ForwardOnly)).Headers.Contains("traceparent").Should().BeFalse(
            "with origination off, a request without an active trace carries no trace headers");
    }

    [TestMethod]
    public async Task SendAsync_ShouldSendTheCurrentTraceContext_GivenForwardOnly()
    {
        using var activity = Source.StartActivity("operation")!;
        (await SentThrough(TracePropagation.ForwardOnly)).Headers.GetValues("traceparent").Should().ContainSingle().Which.Should().Be(activity.Id,
            "with origination off, the SDK still forwards an active trace");
    }

    [TestMethod]
    [DataRow("https://api.example.com/storage/v1/upload/resumable/id")]
    [DataRow("https://API.EXAMPLE.COM/storage/v1/upload/resumable/id")]
    [DataRow("https://abcdefgh.supabase.co/storage/v1/upload/resumable/id")]
    [DataRow("https://abcdefgh.storage.supabase.co/storage/v1/upload/resumable/id")]
    [DataRow("https://abcdefgh.SUPABASE.IN/storage/v1/upload/resumable/id")]
    [DataRow("http://localhost:54321/storage/v1/upload/resumable/id")]
    [DataRow("http://127.0.0.1:54321/storage/v1/upload/resumable/id")]
    [DataRow("http://[::1]:54321/storage/v1/upload/resumable/id")]
    public void Inject_ShouldAddTheTraceContext_GivenASupabaseHost(string requestUrl)
    {
        Activity.Current = null;
        using var request = new HttpRequestMessage(HttpMethod.Patch, requestUrl);
        TraceContext.Inject(request, new Uri("https://api.example.com/storage/v1"), TracePropagation.Enabled);
        request.Headers.Contains("traceparent").Should().BeTrue("the project host, a Supabase platform host and a loopback host get trace headers");
    }

    [TestMethod]
    [DataRow("https://uploads.example.net/resumable/id")]
    [DataRow("https://supabase.co/resumable/id")]
    [DataRow("https://notsupabase.co/resumable/id")]
    [DataRow("https://abcdefgh.supabase.co.example.net/resumable/id")]
    [DataRow("http://127.0.0.2/resumable/id")]
    public void Inject_ShouldAddNoTraceContext_GivenAThirdPartyHost(string requestUrl)
    {
        using var activity = Source.StartActivity("operation")!;
        using var request = new HttpRequestMessage(HttpMethod.Patch, requestUrl);
        TraceContext.Inject(request, new Uri("https://api.example.com/storage/v1"), TracePropagation.Enabled);
        request.Headers.Contains("traceparent").Should().BeFalse("a trace never reaches a third party");
    }

    private static string TraceIdOf(string traceParent) => traceParent.Split('-')[1];

    private static string SpanIdOf(string traceParent) => traceParent.Split('-')[2];

    [TestMethod]
    public async Task SendAsync_ShouldKeepTheCallersTraceParent_GivenTheRequestAlreadyHasOne()
    {
        const string callerTraceParent = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01";
        using var activity = Source.StartActivity("operation")!;
        var sent = await SentThrough(TracePropagation.Enabled, () =>
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "http://localhost/");
            request.Headers.Add("traceparent", callerTraceParent);
            return request;
        });
        sent.Headers.GetValues("traceparent").Should().ContainSingle().Which.Should().Be(callerTraceParent,
            "a header the caller already set wins");
    }

    [TestMethod]
    public async Task SendAsync_ShouldSendW3CBaggage_GivenTheAppReplacedThePropagator()
    {
        using var replaced = PropagatorScope.Replace(ThrowingPropagator());
        using var activity = Source.StartActivity("operation")!;
        activity.AddBaggage("tenant", "acme");
        (await SentThrough(TracePropagation.Enabled)).Headers.GetValues("baggage").Should().ContainSingle().Which.Should().Be("tenant = acme",
            "the SDK writes W3C trace context itself: the app's propagator, like the Correlation-Context default of .NET 8, " +
            "changes nothing and can't fail the request");
    }

    [TestMethod]
    public async Task SendAsync_ShouldSendNoTraceState_GivenTheActivityHasNone()
    {
        using var activity = Source.StartActivity("operation")!;
        (await SentThrough(TracePropagation.Enabled)).Headers.Contains("tracestate").Should().BeFalse("there is no state to forward");
    }

    [TestMethod]
    public async Task SendAsync_ShouldSendNoBaggage_GivenTheActivityHasNone()
    {
        using var activity = Source.StartActivity("operation")!;
        (await SentThrough(TracePropagation.Enabled)).Headers.Contains("baggage").Should().BeFalse("there is no baggage to forward");
    }

    [TestMethod]
    public async Task SendAsync_ShouldOriginateAnUnsampledTraceParent_GivenAHierarchicalActivity()
    {
        using var activity = new Activity("operation").SetIdFormat(ActivityIdFormat.Hierarchical).Start();
        (await SentThrough(TracePropagation.Enabled)).Headers.GetValues("traceparent").Should().ContainSingle().Which.Should().MatchRegex(
            "^00-[0-9a-f]{32}-[0-9a-f]{16}-00$", "a hierarchical id has no W3C form, so the request starts its own trace like one without an activity");
    }

    [TestMethod]
    public async Task PublicSendAsync_ShouldSendTheCurrentTraceContext()
    {
        var handler = new CapturingHandler();
        using var client = new HttpClient(handler);
        using var activity = Source.StartActivity("operation")!;
        (await RetryExecutor.SendAsync(client, () => new HttpRequestMessage(HttpMethod.Get, "http://localhost/"), new RetryOptions())).Dispose();
        handler.Sent!.Headers.Contains("traceparent").Should().BeTrue("tracing is on by default for every caller of the executor");
    }

    [TestMethod]
    public async Task PublicSendAsyncWithCompletionOption_ShouldSendTheCurrentTraceContext()
    {
        var handler = new CapturingHandler();
        using var client = new HttpClient(handler);
        using var activity = Source.StartActivity("operation")!;
        (await RetryExecutor.SendAsync(client, () => new HttpRequestMessage(HttpMethod.Get, "http://localhost/"), new RetryOptions(),
            HttpCompletionOption.ResponseHeadersRead, CancellationToken.None)).Dispose();
        handler.Sent!.Headers.Contains("traceparent").Should().BeTrue();
    }

    private sealed class CapturingHandler : HttpMessageHandler
    {
        private readonly Queue<HttpStatusCode> statuses;

        public CapturingHandler(params HttpStatusCode[] statuses) => this.statuses = new Queue<HttpStatusCode>(statuses);

        public HttpRequestMessage? Sent => this.Received.LastOrDefault();

        public List<HttpRequestMessage> Received { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.Received.Add(request);
            return Task.FromResult(new HttpResponseMessage(this.statuses.Count > 0 ? this.statuses.Dequeue() : HttpStatusCode.OK));
        }
    }

    private static DistributedContextPropagator ThrowingPropagator()
    {
        var propagator = Substitute.For<DistributedContextPropagator>();
        propagator.When(substitute => substitute.Inject(Arg.Any<Activity>(), Arg.Any<object>(), Arg.Any<DistributedContextPropagator.PropagatorSetterCallback>()))
            .Do(_ => throw new InvalidOperationException("broken propagator"));
        return propagator;
    }

    private sealed class PropagatorScope : IDisposable
    {
        private readonly DistributedContextPropagator original = DistributedContextPropagator.Current;

        private PropagatorScope(DistributedContextPropagator replacement) => DistributedContextPropagator.Current = replacement;

        internal static PropagatorScope Replace(DistributedContextPropagator replacement) => new(replacement);

        public void Dispose() => DistributedContextPropagator.Current = this.original;
    }
}
