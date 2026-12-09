using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net.Http;
using Supabase.Core.Diagnostics;

namespace Supabase.Postgrest;

/// <summary>
/// Diagnostics for the Postgrest client, exposed through <see cref="System.Diagnostics"/> so
/// consumers can subscribe with the OpenTelemetry SDK using <see cref="PostgrestDiagnostics.SourceName"/>
/// (<c>AddSource(...)</c> / <c>AddMeter(...)</c>). Emission is zero-cost when nothing is listening.
///
/// Telemetry must never carry secrets or PII: the span URL goes through <see cref="RedactedUrl"/>
/// (Postgrest puts column filters and their values in the query string), the metric carries no URL,
/// and no tag may contain row data, a credential, or other sensitive value.
/// </summary>
internal static class PostgrestInstrumentation
{
    /// <summary>Tag key carrying the logical operation (select/insert/update/upsert/delete/rpc).</summary>
    internal const string OperationTag = "supabase.postgrest.operation";

    /// <summary>Tag key carrying the table a table call targets.</summary>
    internal const string TableTag = "supabase.postgrest.table";

    /// <summary>Tag key carrying the function an RPC call invokes.</summary>
    internal const string FunctionTag = "supabase.postgrest.function";

    internal static readonly ActivitySource Source =
        Instrumentation.CreateActivitySource(typeof(PostgrestInstrumentation).Assembly, PostgrestDiagnostics.SourceName);

    private static readonly Meter Meter =
        Instrumentation.CreateMeter(typeof(PostgrestInstrumentation).Assembly, PostgrestDiagnostics.SourceName);

    private static readonly HttpClientRequestDuration RequestDuration = HttpClientRequestDuration.On(Meter);

    /// <summary>
    /// Maps an HTTP method and the request flags to the logical Postgrest operation name.
    /// A HEAD request (a count) is a read, so it is a select.
    /// </summary>
    /// <param name="method">The HTTP method of the request.</param>
    /// <param name="isInsert">Whether the request is an insert.</param>
    /// <param name="isUpdate">Whether the request is an update.</param>
    /// <param name="isUpsert">Whether the request is an upsert.</param>
    internal static string ResolveOperation(HttpMethod method, bool isInsert, bool isUpdate, bool isUpsert)
    {
        if (isUpsert) return "upsert";
        if (isInsert) return "insert";
        if (isUpdate) return "update";
        if (method == HttpMethod.Delete) return "delete";
        return "select";
    }

    /// <summary>
    /// Starts the span of a call, which parents the client span of each attempt and carries the outcome the caller sees,
    /// tagged per OpenTelemetry HTTP conventions with the URL's query values redacted. Returns null when nothing is listening.
    /// </summary>
    /// <param name="method">The HTTP method of the request.</param>
    /// <param name="uri">The request URI; its query values are redacted before tagging.</param>
    /// <param name="call">What the request is about.</param>
    internal static Activity? StartCallActivity(HttpMethod method, Uri uri, PostgrestCall call)
    {
        var activity = Source.StartActivity($"{method.Method} {uri.AbsolutePath}", ActivityKind.Internal)
            .SetHttpRequestTags(method.Method, uri);

        activity?.SetTag("url.full", RedactionOf(call)(uri));
        foreach (var tag in CallTags(call))
            activity?.SetTag(tag.Key, tag.Value);

        return activity;
    }

    /// <summary>
    /// The instrumentation of each attempt of a call: a client span and an <c>http.client.request.duration</c>
    /// measurement per attempt, both tagged with what the call is about, the span URL's query values redacted.
    /// </summary>
    /// <param name="call">What the request is about.</param>
    internal static HttpAttemptTelemetry AttemptsOf(PostgrestCall call) =>
        new(Source, RequestDuration) { Tags = CallTags(call), FullUrlOf = RedactionOf(call) };

    private static Func<Uri, string> RedactionOf(PostgrestCall call) =>
        call.Function == null ? RedactedUrl.Of : RedactedUrl.OfFunctionCall;

    private static List<KeyValuePair<string, object?>> CallTags(PostgrestCall call)
    {
        var tags = new List<KeyValuePair<string, object?>> { new(OperationTag, call.Operation) };

        if (call.Table != null)
            tags.Add(new KeyValuePair<string, object?>(TableTag, call.Table));

        if (call.Function != null)
            tags.Add(new KeyValuePair<string, object?>(FunctionTag, call.Function));

        return tags;
    }
}
