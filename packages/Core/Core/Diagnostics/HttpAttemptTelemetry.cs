using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http;

namespace Supabase.Core.Diagnostics;

/// <summary>
/// The OpenTelemetry instrumentation of each attempt a client library sends: one HTTP client span and one
/// <c>http.client.request.duration</c> measurement per attempt, so a retried request shows every attempt with its own
/// status and duration. A resent attempt carries <c>http.request.resend_count</c>.
/// </summary>
/// <param name="Source">The activity source of the client library that sends the request.</param>
/// <param name="Duration">The duration instrument on the client library's meter.</param>
internal sealed record HttpAttemptTelemetry(ActivitySource Source, HttpClientRequestDuration Duration)
{
    private const string ResendCountTag = "http.request.resend_count";
    private const string ErrorTypeTag = "error.type";

    /// <summary>The client library's own attributes, set on each attempt's span and measurement.</summary>
    internal IReadOnlyList<KeyValuePair<string, object?>> Tags { get; init; } = Array.Empty<KeyValuePair<string, object?>>();

    /// <summary>The <c>url.full</c> recorded on each attempt's span. Defaults to the URL without its query string.</summary>
    internal Func<Uri, string> FullUrlOf { get; init; } = UrlSanitizer.Sanitize;

    /// <summary>The <c>error.type</c> of a response, or null when it succeeded. Defaults to the status code of a 4xx or 5xx.</summary>
    internal Func<HttpResponseMessage, string?> ErrorTypeOf { get; init; } = StatusCodeErrorType;

    /// <summary>
    /// Starts the client span of an attempt as the current activity, so the attempt's <c>traceparent</c> names it.
    /// Returns null when nothing is listening.
    /// </summary>
    /// <param name="method">The HTTP method of the attempt.</param>
    /// <param name="uri">The URI of the attempt.</param>
    /// <param name="resendCount">How many attempts were sent before this one.</param>
    internal Activity? StartAttempt(HttpMethod method, Uri uri, int resendCount)
    {
        var span = this.Source.StartActivity($"{method.Method} {uri.AbsolutePath}", ActivityKind.Client)
            .SetHttpRequestTags(method.Method, uri);

        if (span == null)
            return null;

        span.SetTag("url.full", this.FullUrlOf(uri));
        foreach (var tag in this.Tags)
            span.SetTag(tag.Key, tag.Value);

        if (resendCount > 0)
            span.SetTag(ResendCountTag, resendCount);

        return span;
    }

    /// <summary>Ends an attempt that received a response.</summary>
    /// <param name="span">The attempt's span, or null when nothing is listening.</param>
    /// <param name="method">The HTTP method of the attempt.</param>
    /// <param name="uri">The URI of the attempt.</param>
    /// <param name="response">The response the attempt received.</param>
    /// <param name="startTimestamp">The <see cref="Stopwatch.GetTimestamp"/> value captured before the attempt.</param>
    internal void EndAttempt(Activity? span, HttpMethod method, Uri uri, HttpResponseMessage response, long startTimestamp)
    {
        var statusCode = (int) response.StatusCode;
        var errorType = this.ErrorTypeOf(response);
        span.SetHttpResponseTags(statusCode);
        MarkFailed(span, errorType);
        this.Record(method, uri, statusCode, errorType, startTimestamp);
    }

    /// <summary>Ends an attempt that received no response.</summary>
    /// <param name="span">The attempt's span, or null when nothing is listening.</param>
    /// <param name="method">The HTTP method of the attempt.</param>
    /// <param name="uri">The URI of the attempt.</param>
    /// <param name="exception">What ended the attempt.</param>
    /// <param name="startTimestamp">The <see cref="Stopwatch.GetTimestamp"/> value captured before the attempt.</param>
    internal void EndAttempt(Activity? span, HttpMethod method, Uri uri, Exception exception, long startTimestamp)
    {
        span.SetFailure(exception);
        this.Record(method, uri, null, exception.GetType().FullName, startTimestamp);
    }

    /// <summary>The status code of a 4xx or 5xx response, the OpenTelemetry <c>error.type</c> of an HTTP response; null otherwise.</summary>
    /// <param name="response">The response an attempt received.</param>
    internal static string? StatusCodeErrorType(HttpResponseMessage response) =>
        (int) response.StatusCode >= 400 ? ((int) response.StatusCode).ToString(CultureInfo.InvariantCulture) : null;

    private static void MarkFailed(Activity? span, string? errorType)
    {
        if (span == null || errorType == null)
            return;

        span.SetTag(ErrorTypeTag, errorType);
        span.SetStatus(ActivityStatusCode.Error);
    }

    private void Record(HttpMethod method, Uri uri, int? statusCode, string? errorType, long startTimestamp)
    {
        if (!this.Duration.Enabled)
            return;

        var tags = HttpClientRequestDuration.TagsOf(method, uri, statusCode, errorType);
        foreach (var tag in this.Tags)
            tags.Add(tag);

        this.Duration.Record(startTimestamp, tags);
    }
}
