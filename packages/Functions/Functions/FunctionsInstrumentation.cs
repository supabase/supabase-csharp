using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net.Http;
using Supabase.Core.Diagnostics;

namespace Supabase.Functions;

/// <summary>
/// Diagnostics for the Functions client, exposed through <see cref="System.Diagnostics"/> so
/// consumers can subscribe with the OpenTelemetry SDK using <see cref="FunctionsDiagnostics.SourceName"/>
/// (<c>AddSource(...)</c> / <c>AddMeter(...)</c>). Emission is zero-cost when nothing is listening.
///
/// Telemetry must never carry secrets or PII: URLs are recorded without their query string and
/// no tag may contain the request body, a token, or other sensitive value. The invoked function
/// name is recorded (it is part of the path), but never the payload.
/// </summary>
internal static class FunctionsInstrumentation
{
    /// <summary>Tag key carrying the invoked function name (OpenTelemetry FaaS convention).</summary>
    internal const string FunctionNameTag = "faas.invoked_name";

    /// <summary>The header the Edge Functions relay sets on an error it returns in place of the function.</summary>
    internal const string RelayErrorHeader = "x-relay-error";

    internal static readonly ActivitySource Source =
        Instrumentation.CreateActivitySource(typeof(FunctionsInstrumentation).Assembly, FunctionsDiagnostics.SourceName);

    private static readonly Meter Meter =
        Instrumentation.CreateMeter(typeof(FunctionsInstrumentation).Assembly, FunctionsDiagnostics.SourceName);

    private static readonly HttpClientRequestDuration RequestDuration = HttpClientRequestDuration.On(Meter);

    /// <summary>
    /// Starts the span of an invocation, which parents the client span of each attempt and carries the outcome the caller
    /// sees, tagged per OpenTelemetry HTTP conventions with the sanitized (query-less) URL. Returns null when nothing is listening.
    /// </summary>
    /// <param name="method">The HTTP method of the request.</param>
    /// <param name="uri">The request URI, sanitized before tagging.</param>
    /// <param name="functionName">The invoked function name.</param>
    internal static Activity? StartInvokeActivity(HttpMethod method, Uri uri, string functionName)
    {
        var activity = Source.StartActivity($"{method.Method} {uri.AbsolutePath}", ActivityKind.Internal)
            .SetHttpRequestTags(method.Method, uri);

        activity?.SetTag(FunctionNameTag, functionName);
        return activity;
    }

    /// <summary>
    /// The instrumentation of each attempt of an invocation: a client span and an <c>http.client.request.duration</c>
    /// measurement per attempt, tagged with the invoked function name. A relayed error counts as a failure even on a
    /// success status.
    /// </summary>
    /// <param name="functionName">The invoked function name.</param>
    internal static HttpAttemptTelemetry AttemptsOf(string functionName) =>
        new(Source, RequestDuration)
        {
            Tags = [new KeyValuePair<string, object?>(FunctionNameTag, functionName)],
            ErrorTypeOf = ErrorTypeOf
        };

    private static string? ErrorTypeOf(HttpResponseMessage response) =>
        response.Headers.Contains(RelayErrorHeader) ? RelayErrorHeader : HttpAttemptTelemetry.StatusCodeErrorType(response);
}
