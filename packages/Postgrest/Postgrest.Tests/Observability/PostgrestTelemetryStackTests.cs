using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.Observability;

/// <summary>
/// A call to <c>list_users_by_status</c> against a live PostgREST, with a listener on the <c>supabase.postgrest</c> source,
/// emits a client span named for the request path, tagged with the function and a URL whose every query value is redacted
/// (database.observability.client_spans).
/// </summary>
[TestClass]
[TestCategory("E2E")]
[DoNotParallelize]
public class PostgrestTelemetryStackTests
{
    private const string FunctionName = "list_users_by_status";

    private readonly ActivitySource testSource = new("Postgrest.Tests.TelemetryStack");
    private readonly List<Activity> spans = new();
    private ActivityListener listener = null!;

    [TestInitialize]
    public void Listen()
    {
        this.listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == PostgrestDiagnostics.SourceName || source == this.testSource,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                lock (this.spans)
                    this.spans.Add(activity);
            }
        };
        ActivitySource.AddActivityListener(this.listener);
    }

    [TestCleanup]
    public void StopListening()
    {
        this.listener.Dispose();
        this.testSource.Dispose();
    }

    [TestMethod]
    public async Task CallFunction_ShouldEmitAClientSpanWithEveryQueryValueRedacted()
    {
        var traceId = await this.CallFunctionInATraceOfItsOwn();
        var span = this.ClientSpansOf(traceId).Should().ContainSingle().Subject;
        using (new AssertionScope())
        {
            span.OperationName.Should().Be($"POST {new Uri(LocalStack.RestUrl).AbsolutePath}/rpc/{FunctionName}");
            span.GetTagItem("supabase.postgrest.operation").Should().Be("rpc");
            span.GetTagItem("supabase.postgrest.function").Should().Be(FunctionName);
            span.GetTagItem("server.port").Should().Be(new Uri(LocalStack.RestUrl).Port);
            QueryOf(span).Should().BeEquivalentTo(new[] { "select=REDACTED", "order=REDACTED", "limit=REDACTED" },
                "on an rpc call the query may carry the function's arguments, so no value is kept");
        }
    }

    private async Task<ActivityTraceId> CallFunctionInATraceOfItsOwn()
    {
        using var root = this.testSource.StartActivity("test")!;
        await LocalStack.Client().CallFunction<User>(FunctionName, new { wanted_status = "ONLINE" })
            .Select("username").Order("username", Ordering.Ascending).Limit(1).Get();
        return root.TraceId;
    }

    private IEnumerable<Activity> ClientSpansOf(ActivityTraceId traceId)
    {
        lock (this.spans)
            return this.spans.Where(span => span.TraceId == traceId && span.Kind == ActivityKind.Client).ToArray();
    }

    private static IEnumerable<string> QueryOf(Activity span)
    {
        var url = (string) span.GetTagItem("url.full")!;
        return url.Substring(url.IndexOf('?') + 1).Split('&');
    }
}
