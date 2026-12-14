using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Core.Diagnostics;
using Supabase.Core.Http;

namespace Core.Tests.Http;

/// <summary>
/// The telemetry <see cref="RetryExecutor"/> emits for each attempt: an HTTP client span and an
/// <c>http.client.request.duration</c> measurement per attempt, the resend count of a retry, and a <c>traceparent</c>
/// that names the attempt's own span.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class RetryExecutorTelemetryTests
{
    private const string LibraryTag = "supabase.test.operation";
    private const string LibraryTagValue = "select";
    private const string RedactedUrl = "http://localhost/todos?name=REDACTED";
    private const string RelayError = "x-relay-error";

    private static readonly RetryRule RetriesUnavailable = new()
    {
        MaxRetries = 2,
        RetryableStatusCodes = new HashSet<int> { 503 },
        BaseDelay = TimeSpan.FromMilliseconds(1),
        MaxDelay = TimeSpan.FromMilliseconds(1)
    };

    private readonly List<Activity> spans = new();
    private readonly List<Dictionary<string, object?>> measurements = new();
    private ActivitySource source = null!;
    private Meter meter = null!;
    private ActivityListener activityListener = null!;
    private MeterListener meterListener = null!;
    private HttpAttemptTelemetry telemetry = null!;

    [TestInitialize]
    public void SetUp()
    {
        var name = $"supabase.test.{Guid.NewGuid():N}";
        this.source = new ActivitySource(name);
        this.meter = new Meter(name);
        this.activityListener = new ActivityListener
        {
            ShouldListenTo = listened => listened == this.source,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = this.spans.Add
        };
        ActivitySource.AddActivityListener(this.activityListener);
        this.meterListener = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter == this.meter)
                    listener.EnableMeasurementEvents(instrument);
            }
        };
        this.meterListener.SetMeasurementEventCallback<double>((_, _, tags, _) => this.measurements.Add(ToDictionary(tags)));
        this.meterListener.Start();
        this.telemetry = new HttpAttemptTelemetry(this.source, HttpClientRequestDuration.On(this.meter));
    }

    [TestCleanup]
    public void TearDown()
    {
        this.activityListener.Dispose();
        this.meterListener.Dispose();
        this.meter.Dispose();
        this.source.Dispose();
    }

    [TestMethod]
    public async Task SendAsync_ShouldStartAClientSpanPerAttempt_GivenARetriedRequest()
    {
        await this.Send(Responding(HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK));
        this.spans.Select(span => (span.Kind, span.GetTagItem("http.response.status_code"))).Should().Equal(
            [(ActivityKind.Client, 503), (ActivityKind.Client, 200)],
            "OpenTelemetry describes each physical HTTP request, a resend included, with a client span of its own");
    }

    [TestMethod]
    public async Task SendAsync_ShouldCountTheResends_GivenARetriedRequest()
    {
        await this.Send(Responding(HttpStatusCode.ServiceUnavailable, HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK));
        this.spans.Select(span => span.GetTagItem("http.request.resend_count")).Should().Equal(
            [null, 1, 2], "OpenTelemetry sets http.request.resend_count on a resend and leaves it off the first attempt");
    }

    [TestMethod]
    public async Task SendAsync_ShouldRecordADurationPerAttempt_GivenARetriedRequest()
    {
        await this.Send(Responding(HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK));
        this.measurements.Select(tags => tags["http.response.status_code"]).Should().Equal(
            [503, 200], "http.client.request.duration measures each physical request, so a backoff is in none of them");
    }

    [TestMethod]
    public async Task SendAsync_ShouldNameEachAttemptsSpanInItsTraceparent_GivenARetriedRequest()
    {
        var traceParents = new List<string>();
        await this.Send(request =>
        {
            traceParents.Add(request.Headers.GetValues("traceparent").Single());
            return new HttpResponseMessage(traceParents.Count == 1 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK);
        });
        traceParents.Should().Equal(this.spans.Select(span => span.Id),
            "client.observability.trace_origination: every attempt carries the trace id of the first and a parent-id of its own");
    }

    [TestMethod]
    public async Task SendAsync_ShouldTagEachAttemptWithTheLibraryAttributes()
    {
        this.telemetry = this.telemetry with { Tags = [new KeyValuePair<string, object?>(LibraryTag, LibraryTagValue)] };
        await this.Send(Responding(HttpStatusCode.OK));
        using (new AssertionScope())
        {
            this.spans.Single().GetTagItem(LibraryTag).Should().Be(LibraryTagValue);
            this.measurements.Single()[LibraryTag].Should().Be(LibraryTagValue);
        }
    }

    [TestMethod]
    public async Task SendAsync_ShouldRecordTheFullUrlOfTheLibrary()
    {
        this.telemetry = this.telemetry with { FullUrlOf = _ => RedactedUrl };
        await this.Send(Responding(HttpStatusCode.OK));
        this.spans.Single().GetTagItem("url.full").Should().Be(RedactedUrl);
    }

    [TestMethod]
    public async Task SendAsync_ShouldRecordTheUrlWithoutItsQuery_GivenNoLibraryFullUrl()
    {
        await this.Send(Responding(HttpStatusCode.OK));
        this.spans.Single().GetTagItem("url.full").Should().Be("http://localhost/todos", "a query string can carry a credential");
    }

    [TestMethod]
    public async Task SendAsync_ShouldMarkTheAttemptFailed_GivenTheLibraryClassifiesTheResponseAsAnError()
    {
        this.telemetry = this.telemetry with { ErrorTypeOf = _ => RelayError };
        await this.Send(Responding(HttpStatusCode.OK));
        using (new AssertionScope())
        {
            this.spans.Single().Status.Should().Be(ActivityStatusCode.Error);
            this.spans.Single().GetTagItem("error.type").Should().Be(RelayError);
            this.measurements.Single()["error.type"].Should().Be(RelayError);
        }
    }

    [TestMethod]
    public async Task SendAsync_ShouldRecordTheStatusCodeAsTheErrorType_GivenAFailedStatus()
    {
        await this.Send(Responding(HttpStatusCode.NotFound));
        this.measurements.Single()["error.type"].Should().Be("404");
    }

    [TestMethod]
    public async Task SendAsync_ShouldRecordNoErrorType_GivenASuccess()
    {
        await this.Send(Responding(HttpStatusCode.OK));
        using (new AssertionScope())
        {
            this.spans.Single().Status.Should().Be(ActivityStatusCode.Unset);
            this.measurements.Single().Should().NotContainKey("error.type");
        }
    }

    [TestMethod]
    public async Task SendAsync_ShouldRecordTheExceptionAsTheErrorType_GivenATransportFailure()
    {
        var send = () => this.Send(_ => throw new HttpRequestException("unreachable"), RetryRule.None);
        await send.Should().ThrowAsync<HttpRequestException>();
        using (new AssertionScope())
        {
            this.spans.Single().Status.Should().Be(ActivityStatusCode.Error);
            this.measurements.Single()["error.type"].Should().Be(typeof(HttpRequestException).FullName);
            this.measurements.Single().Should().NotContainKey("http.response.status_code");
        }
    }

    [TestMethod]
    public async Task SendAsync_ShouldRecordTheAttempt_GivenTheCallerCancels()
    {
        using var cancellation = new CancellationTokenSource();
        var send = () => this.Send(_ =>
        {
            cancellation.Cancel();
            cancellation.Token.ThrowIfCancellationRequested();
            return new HttpResponseMessage(HttpStatusCode.OK);
        }, RetriesUnavailable, cancellation.Token);
        await send.Should().ThrowAsync<OperationCanceledException>();
        this.measurements.Single()["error.type"].Should().Be(typeof(OperationCanceledException).FullName);
    }

    [TestMethod]
    public async Task SendAsync_ShouldReturnTheResponse_GivenNothingListensToTheTelemetry()
    {
        using var unlistenedSource = new ActivitySource($"supabase.unlistened.{Guid.NewGuid():N}");
        using var unlistenedMeter = new Meter(unlistenedSource.Name);
        this.telemetry = new HttpAttemptTelemetry(unlistenedSource, HttpClientRequestDuration.On(unlistenedMeter));
        using var client = new HttpClient(new StubHandler(Responding(HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK)));
        using var response = await this.SendThrough(client, RetriesUnavailable, CancellationToken.None);
        response.StatusCode.Should().Be(HttpStatusCode.OK, "instrumentation without a listener costs the call nothing");
    }

    private async Task Send(Func<HttpRequestMessage, HttpResponseMessage> respond, RetryRule? rule = null, CancellationToken cancellationToken = default)
    {
        using var client = new HttpClient(new StubHandler(respond));
        using var response = await this.SendThrough(client, rule ?? RetriesUnavailable, cancellationToken);
    }

    private Task<HttpResponseMessage> SendThrough(HttpClient client, RetryRule rule, CancellationToken cancellationToken) =>
        RetryExecutor.SendAsync(client, () => new HttpRequestMessage(HttpMethod.Get, "http://localhost/todos?name=secret"),
            rule, null, this.telemetry, TracePropagation.Enabled, null, TimeProvider.System, HttpCompletionOption.ResponseContentRead, cancellationToken);

    private static Func<HttpRequestMessage, HttpResponseMessage> Responding(params HttpStatusCode[] statuses)
    {
        var remaining = new Queue<HttpStatusCode>(statuses);
        return _ => new HttpResponseMessage(remaining.Dequeue());
    }

    private static Dictionary<string, object?> ToDictionary(ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var values = new Dictionary<string, object?>();
        foreach (var tag in tags)
            values[tag.Key] = tag.Value;
        return values;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
