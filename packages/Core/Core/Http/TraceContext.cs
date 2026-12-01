using System.Diagnostics;
using System.Net.Http.Headers;

namespace Supabase.Core.Http;

internal static class TraceContext
{
    private const string TraceParentHeader = "traceparent";
    private const string TraceStateHeader = "tracestate";

    /// <summary>
    /// Adds the W3C trace context to <paramref name="headers"/>: the current activity's when there is one, whatever
    /// propagator the app configured, so every runtime sends the same headers; otherwise a new unsampled
    /// <c>traceparent</c> so every request carries a trace id. A header the caller already set is kept.
    /// </summary>
    /// <param name="headers">The headers of the request being sent.</param>
    /// <param name="propagation">Whether the SDK may add trace context.</param>
    /// <param name="originatedTraceId">The trace id of the call when it spans several requests, so they share a trace.</param>
    internal static void Inject(HttpHeaders headers, TracePropagation propagation, ActivityTraceId? originatedTraceId = null)
    {
        if (propagation == TracePropagation.Disabled)
            return;

        var activity = Activity.Current;
        if (activity is not { IdFormat: ActivityIdFormat.W3C })
        {
            headers.AddUnsampledTraceParent(originatedTraceId ?? ActivityTraceId.CreateRandom());
            return;
        }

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
