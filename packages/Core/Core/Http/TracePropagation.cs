namespace Supabase.Core.Http;

/// <summary>
/// Whether the SDK adds trace context (<c>traceparent</c>, <c>tracestate</c>, <c>baggage</c>) to the requests it sends.
/// </summary>
/// <remarks>
/// The trace id of the <c>traceparent</c> a failed request was sent with is on the exception the SDK throws for it:
/// read it with <see cref="TraceIdExtensions.GetTraceId"/>.
/// </remarks>
public enum TracePropagation
{
    /// <summary>
    /// Adds the context of <see cref="System.Diagnostics.Activity.Current"/> to every request. Without an active activity, adds
    /// an unsampled <c>traceparent</c> (flags <c>00</c>) with a new trace id per call, shared by its retries, so the Supabase logs of
    /// every request carry a trace id. A <c>traceparent</c> already set on the request is kept.
    /// </summary>
    Enabled,

    /// <summary>The SDK adds no trace context itself.</summary>
    Disabled,

    /// <summary>
    /// Adds the context of <see cref="System.Diagnostics.Activity.Current"/> to every request, like <see cref="Enabled"/>, but
    /// originates no trace: a request sent without an active activity carries no trace context.
    /// </summary>
    ForwardOnly
}
