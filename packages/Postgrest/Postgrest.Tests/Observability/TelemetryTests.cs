using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Support;
using Supabase.Postgrest;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Exceptions;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.WriteRowValues;
using Supabase.TestSupport;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.Observability;

/// <summary>
///     The diagnostics the SDK emits through <c>System.Diagnostics</c> (the "supabase.postgrest"
///     ActivitySource and Meter): an HTTP client span and a duration histogram, tagged per OpenTelemetry HTTP
///     conventions — and the sanitization rule that telemetry must never carry a query string or a filter value.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class TelemetryTests
{
    private const string SecretFilterValue = "secret-filter-value-42";

    private readonly List<Activity> activities = new();
    private readonly List<KeyValuePair<double, Dictionary<string, object?>>> measurements = new();
    private readonly List<Instrument> instruments = new();
    private ActivityListener activityListener = null!;
    private MeterListener meterListener = null!;
    private WireMockServer server = null!;
    private Client client = null!;

    [Table("todos")]
    private class Todo : BaseModel
    {
        [PrimaryKey("id", false)] public int Id { get; set; }
        [Column("name")] public string? Name { get; set; }
    }

    private sealed record TodoChanges(IReadOnlyDictionary<string, object?> Values) : IPostgrestUpdate<Todo>;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.client = new Client(this.server.Url!, new ClientOptions());
        this.activityListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == PostgrestDiagnostics.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity => this.activities.Add(activity)
        };
        ActivitySource.AddActivityListener(this.activityListener);
        this.meterListener = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name != PostgrestDiagnostics.SourceName)
                    return;
                this.instruments.Add(instrument);
                listener.EnableMeasurementEvents(instrument);
            }
        };
        this.meterListener.SetMeasurementEventCallback<double>((_, value, tags, _) =>
        {
            var tagValues = new Dictionary<string, object?>();
            foreach (var tag in tags)
                tagValues[tag.Key] = tag.Value;
            this.measurements.Add(new KeyValuePair<double, Dictionary<string, object?>>(value, tagValues));
        });
        this.meterListener.Start();
    }

    [TestCleanup]
    public void TearDown()
    {
        this.activityListener.Dispose();
        this.meterListener.Dispose();
        this.server.Stop();
    }

    [TestMethod]
    public async Task HttpSpan_ShouldRedactFilterValuesInTheUrlAndKeepTheirKeys()
    {
        this.MockTodosOk();
        await this.FilteredGet();
        this.SingleHttpSpan().GetTagItem("url.full").Should().Be($"{this.server.Url}/todos?name=REDACTED",
            "the query keys are kept but the filter value must never be recorded");
    }

    [TestMethod]
    public async Task HttpSpan_ShouldKeepTheValuesOfTheKeysThatOnlyShapeTheResult()
    {
        this.MockTodosOk();
        await this.client.Table<Todo>().Select("id,name").Filter("name", Operator.Equals, SecretFilterValue)
            .Order("id", Ordering.Descending).Limit(10).Offset(5).Get();
        var url = (string) this.SingleHttpSpan().GetTagItem("url.full")!;
        var query = url.Substring(url.IndexOf('?') + 1).Split('&').Select(Uri.UnescapeDataString);
        query.Should().BeEquivalentTo("select=id,name", "name=REDACTED", "order=id.desc.nullsfirst", "limit=10", "offset=5");
    }

    [TestMethod]
    public async Task HttpSpan_ShouldRedactEveryQueryValue_GivenAFunctionCall()
    {
        this.MockRpcOk();
        await this.client.CallFunction<Todo>("get_scores").Select("id").Order("id", Ordering.Descending).Limit(10).Offset(5).Get();
        var url = (string) this.HttpSpan("POST /rpc/get_scores").GetTagItem("url.full")!;
        url.Substring(url.IndexOf('?') + 1).Split('&').Should().BeEquivalentTo(
            new[] { "select=REDACTED", "order=REDACTED", "limit=REDACTED", "offset=REDACTED" },
            "database.observability.client_spans: on an rpc call every query value is redacted, the keys that shape the result included");
    }

    [TestMethod]
    public async Task CallSpan_ShouldCarryTheRedactedUrl_GivenAFunctionCall()
    {
        this.MockRpcOk();
        await this.client.CallFunction<Todo>("get_scores").Limit(10).Get();
        this.activities.Single(a => a.Kind == ActivityKind.Internal).GetTagItem("url.full")
            .Should().Be($"{this.server.Url}/rpc/get_scores?limit=REDACTED", "the call span is redacted like its attempts");
    }

    [TestMethod]
    public void Telemetry_ShouldRecordNothing_GivenACallRejectedBeforeSending()
    {
        Action update = () => this.client.Table<Todo>().Update();
        update.Should().Throw<ArgumentException>();
        new { Spans = this.activities.Count, Measurements = this.measurements.Count }.Should().Be(new { Spans = 0, Measurements = 0 },
            "database.observability.client_spans: a call the SDK rejects before it sends anything emits neither a span nor a measurement");
    }

    [TestMethod]
    public async Task HttpSpan_ShouldRedactEveryOccurrenceOfARepeatedKey()
    {
        this.MockTodosOk();
        await this.client.Table<Todo>().Filter("id", Operator.GreaterThan, 18).Filter("id", Operator.LessThan, 65).Get();
        this.SingleHttpSpan().GetTagItem("url.full").Should().Be($"{this.server.Url}/todos?id=REDACTED&id=REDACTED");
    }

    [TestMethod]
    public async Task HttpSpan_ShouldFollowOpenTelemetryConventions()
    {
        this.MockTodosOk();
        await this.FilteredGet();
        var span = this.SingleHttpSpan();
        span.Kind.Should().Be(ActivityKind.Client);
        span.GetTagItem("http.request.method").Should().Be("GET");
        span.GetTagItem("http.response.status_code").Should().Be(200);
    }

    [TestMethod]
    public async Task HttpSpan_ShouldTagTheOperationAndTable_GivenATableCall()
    {
        this.MockTodosOk();
        await this.FilteredGet();
        var span = this.SingleHttpSpan();
        span.GetTagItem("supabase.postgrest.operation").Should().Be("select");
        span.GetTagItem("supabase.postgrest.table").Should().Be("todos");
        span.GetTagItem("supabase.postgrest.function").Should().BeNull();
    }

    [TestMethod]
    public async Task HttpSpan_ShouldTagTheUpdateOperation_GivenAnUpdateFromRowValues()
    {
        this.server.Given(Request.Create().WithPath("/todos").UsingPatch())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("[]"));
        await this.client.Table<Todo>().Filter("id", Operator.Equals, 1).UpdateAsync(new TodoChanges(new Dictionary<string, object?> { ["name"] = "a" }));
        this.HttpSpan("PATCH /todos").GetTagItem("supabase.postgrest.operation")
            .Should().Be("update");
    }

    [TestMethod]
    public async Task HttpSpan_ShouldTagTheOperationAndFunction_GivenAnRpcCall()
    {
        this.MockRpcOk();
        await this.client.Rpc("get_scores", null);
        var span = this.HttpSpan("POST /rpc/get_scores");
        span.GetTagItem("supabase.postgrest.operation").Should().Be("rpc");
        span.GetTagItem("supabase.postgrest.function").Should().Be("get_scores");
        span.GetTagItem("supabase.postgrest.table").Should().BeNull();
    }

    [TestMethod]
    public async Task HttpSpan_ShouldTagACountAsASelect()
    {
        this.server.Given(Request.Create().WithPath("/todos").UsingHead())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Range", "0-0/1"));
        await this.client.Table<Todo>().Count(CountType.Exact);
        this.HttpSpan("HEAD /todos")
            .GetTagItem("supabase.postgrest.operation").Should().Be("select");
    }

    [TestMethod]
    public async Task HttpSpan_ShouldBeMarkedAnError_GivenAFailedRequest()
    {
        this.server.Given(Request.Create().WithPath("/todos").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(500).WithBody("{\"message\":\"boom\"}"));
        await ((Func<Task>) this.FilteredGet).Should().ThrowAsync<PostgrestException>();
        var span = this.SingleHttpSpan();
        span.Status.Should().Be(ActivityStatusCode.Error);
        span.GetTagItem("http.response.status_code").Should().Be(500);
    }

    [TestMethod]
    public async Task DurationHistogram_ShouldBeTheStandardHttpClientInstrument()
    {
        this.MockTodosOk();
        await this.FilteredGet();
        this.instruments.Should().ContainSingle().Which.Name.Should().Be("http.client.request.duration");
    }

    [TestMethod]
    public async Task DurationHistogram_ShouldMeasureInSeconds()
    {
        this.MockTodosOk();
        await this.FilteredGet();
        this.instruments.Single().Unit.Should().Be("s");
    }

    [TestMethod]
    public async Task DurationHistogram_ShouldBeDescribed()
    {
        this.MockTodosOk();
        await this.FilteredGet();
        this.instruments.Single().Description.Should().Be("Duration of HTTP client requests.");
    }

    [TestMethod]
    public async Task DurationHistogram_ShouldRecordTheElapsedSeconds()
    {
        this.MockTodosOk();
        await this.FilteredGet();
        this.measurements.Single().Key.Should().BeInRange(0.000001, 30);
    }

    [TestMethod]
    public async Task DurationHistogram_ShouldCarryTheHttpAndTableAttributes_GivenATableCall()
    {
        this.MockTodosOk();
        await this.FilteredGet();
        this.measurements.Single().Value.Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["http.request.method"] = "GET",
            ["server.address"] = "localhost",
            ["server.port"] = this.server.Port,
            ["url.scheme"] = "http",
            ["http.response.status_code"] = 200,
            ["supabase.postgrest.operation"] = "select",
            ["supabase.postgrest.table"] = "todos"
        });
    }

    [TestMethod]
    public async Task DurationHistogram_ShouldCarryTheFunctionAttribute_GivenAnRpcCall()
    {
        this.MockRpcOk();
        await this.client.Rpc("get_scores", null);
        this.measurements.Single().Value.Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["http.request.method"] = "POST",
            ["server.address"] = "localhost",
            ["server.port"] = this.server.Port,
            ["url.scheme"] = "http",
            ["http.response.status_code"] = 200,
            ["supabase.postgrest.operation"] = "rpc",
            ["supabase.postgrest.function"] = "get_scores"
        });
    }

    [TestMethod]
    public async Task DurationHistogram_ShouldCarryTheErrorType_GivenAFailedRequest()
    {
        this.server.Given(Request.Create().WithPath("/todos").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(500).WithBody("{\"message\":\"boom\"}"));
        await ((Func<Task>) this.FilteredGet).Should().ThrowAsync<PostgrestException>();
        this.measurements.Single().Value.Should().Contain(new KeyValuePair<string, object?>("error.type", "500"));
    }

    [TestMethod]
    [DataRow("GET", false, false, false, "select")]
    [DataRow("HEAD", false, false, false, "select")]
    [DataRow("POST", true, false, false, "insert")]
    [DataRow("PATCH", false, true, false, "update")]
    [DataRow("POST", true, false, true, "upsert")]
    [DataRow("DELETE", false, false, false, "delete")]
    public void ResolveOperation_ShouldNameTheLogicalOperation(string method, bool isInsert, bool isUpdate, bool isUpsert, string expected) =>
        PostgrestInstrumentation.ResolveOperation(new System.Net.Http.HttpMethod(method), isInsert, isUpdate, isUpsert).Should().Be(expected);

    [TestMethod]
    public async Task DurationHistogram_ShouldCarryNoUrl()
    {
        this.MockTodosOk();
        await this.FilteredGet();
        this.measurements.Single().Value.Keys.Should().NotContain(key => key.StartsWith("url.") && key != "url.scheme");
    }

    [TestMethod]
    public async Task Telemetry_ShouldNeverContainAFilterValue()
    {
        this.MockTodosOk();
        await this.FilteredGet();
        var recorded = this.activities
            .SelectMany(a => a.TagObjects)
            .Select(tag => tag.Value?.ToString() ?? "")
            .Concat(this.measurements.SelectMany(m => m.Value.Values).Select(v => v?.ToString() ?? ""))
            .Concat(this.activities.Select(a => a.DisplayName));
        recorded.Should().NotContain(value => value.Contains(SecretFilterValue),
            "no span name, tag, or metric dimension may contain a column filter value");
    }

    private Task<Supabase.Postgrest.Responses.ModeledResponse<Todo>> FilteredGet() =>
        this.client.Table<Todo>().Filter("name", Operator.Equals, SecretFilterValue).Get();

    private void MockTodosOk() =>
        this.server.Given(Request.Create().WithPath("/todos").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("[]"));

    private void MockRpcOk() =>
        this.server.Given(Request.Create().WithPath("/rpc/get_scores").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("[]"));

    [TestMethod]
    public async Task HttpSpan_ShouldBeEmittedPerAttempt_GivenARetriedRead()
    {
        await this.GetRetriedOnce();
        this.activities.Where(a => a.Kind == ActivityKind.Client).Select(a => a.GetTagItem("http.response.status_code"))
            .Should().Equal([503, 200], "OpenTelemetry describes each physical HTTP request with a client span of its own");
    }

    [TestMethod]
    public async Task HttpSpan_ShouldCountTheResend_GivenARetriedRead()
    {
        await this.GetRetriedOnce();
        this.activities.Where(a => a.Kind == ActivityKind.Client).Select(a => a.GetTagItem("http.request.resend_count"))
            .Should().Equal([null, 1], "OpenTelemetry sets http.request.resend_count on a resend only");
    }

    [TestMethod]
    public async Task HttpSpan_ShouldCarryTheRedactedUrlAndTheTable_GivenAnyAttempt()
    {
        await this.GetRetriedOnce(SecretFilterValue);
        this.activities.Where(a => a.Kind == ActivityKind.Client).Select(a => (a.GetTagItem("url.full"), a.GetTagItem("supabase.postgrest.table")))
            .Should().AllBeEquivalentTo(($"{this.server.Url}/todos?name=REDACTED", "todos"), "a resend is redacted and tagged like the first attempt");
    }

    [TestMethod]
    public async Task CallSpan_ShouldParentTheAttemptsWithTheFinalStatus_GivenARetriedRead()
    {
        await this.GetRetriedOnce();
        var call = this.activities.Single(a => a.Kind == ActivityKind.Internal);
        using (new AssertionScope())
        {
            call.OperationName.Should().Be("GET /todos");
            call.GetTagItem("http.response.status_code").Should().Be(200, "the call span carries the outcome the caller sees");
            this.activities.Where(a => a.Kind == ActivityKind.Client).Select(a => a.ParentSpanId).Should().AllBeEquivalentTo(call.SpanId);
        }
    }

    [TestMethod]
    public async Task DurationHistogram_ShouldRecordEachAttempt_GivenARetriedRead()
    {
        await this.GetRetriedOnce();
        this.measurements.Select(m => m.Value["http.response.status_code"])
            .Should().Equal([503, 200], "http.client.request.duration measures each physical request, so no backoff is in it");
    }

    private async Task GetRetriedOnce(string? filterValue = null)
    {
        var clock = new FakeTimeProvider();
        var logs = new LogCapture();
        this.server.Given(Request.Create().WithPath("/todos").UsingGet()).InScenario("retry").WillSetStateTo("retried")
            .RespondWith(Response.Create().WithStatusCode(503));
        this.server.Given(Request.Create().WithPath("/todos").UsingGet()).InScenario("retry").WhenStateIs("retried")
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("[]"));
        var client = new Client(this.server.Url!, new ClientOptions { TimeProvider = clock, Logger = logs.Logger });
        var table = client.Table<Todo>();
        var request = filterValue == null ? table.Get() : table.Filter("name", Operator.Equals, filterValue).Get();
        await new ScheduledRetries(clock, logs).RunUntilCompleted(request);
    }

    private Activity SingleHttpSpan() => this.HttpSpan("GET /todos");

    private Activity HttpSpan(string operationName) =>
        this.activities.Single(a => a.OperationName == operationName && a.Kind == ActivityKind.Client);
}
