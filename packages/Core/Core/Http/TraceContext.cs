using System;
using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;

namespace Supabase.Core.Http;

internal static class TraceContext
{
    private const string TraceParentHeader = "traceparent";
    private const string TraceStateHeader = "tracestate";

    /// <summary>
    /// Adds the W3C trace context to <paramref name="headers"/>: the current activity's when there is one, whatever
    /// propagator the app configured, so every runtime sends the same headers; otherwise, unless
    /// <paramref name="propagation"/> forwards only, a new unsampled <c>traceparent</c> so every request carries a trace id.
    /// A header the caller already set is kept.
    /// </summary>
    /// <param name="headers">The headers of a request to the service the client was created for.</param>
    /// <param name="propagation">Whether the SDK may add trace context.</param>
    /// <param name="originatedTraceId">The trace id of the call when it spans several requests, so they share a trace.</param>
    internal static void Inject(HttpHeaders headers, TracePropagation propagation, ActivityTraceId? originatedTraceId = null)
    {
        if (propagation == TracePropagation.Disabled)
            return;

        if (Activity.Current is { IdFormat: ActivityIdFormat.W3C } activity)
            headers.AddContextOf(activity);
        else if (propagation == TracePropagation.Enabled)
            headers.AddUnsampledTraceParent(originatedTraceId ?? OriginatedTraceIds.NewTraceId());
    }

    /// <summary>
    /// Adds the W3C trace context to a request whose URL the server returned, only when it goes to the host of
    /// <paramref name="serviceUrl"/>, a Supabase platform host or a loopback host, so a trace never reaches a third party.
    /// </summary>
    /// <param name="request">The request being sent.</param>
    /// <param name="serviceUrl">The URL of the service the client was created for.</param>
    /// <param name="propagation">Whether the SDK may add trace context.</param>
    /// <param name="originatedTraceId">The trace id of the call when it spans several requests, so they share a trace.</param>
    internal static void Inject(HttpRequestMessage request, Uri serviceUrl, TracePropagation propagation, ActivityTraceId? originatedTraceId = null)
    {
        if (SupabaseHosts.Serve(request.RequestUri!, serviceUrl))
            Inject(request.Headers, propagation, originatedTraceId);
    }

    private static void AddContextOf(this HttpHeaders headers, Activity activity)
    {
        headers.AddUnlessPresent(TraceParentHeader, activity.Id);
        headers.AddUnlessPresent(TraceStateHeader, activity.TraceStateString);
        headers.AddUnlessPresent(W3CBaggage.Header, W3CBaggage.Format(activity.Baggage));
    }

    private static void AddUnlessPresent(this HttpHeaders headers, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value) && !headers.Contains(name))
            headers.TryAddWithoutValidation(name, value);
    }
}
