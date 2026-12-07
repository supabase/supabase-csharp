using System.Diagnostics;
using System.Linq;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;

namespace Supabase.Core.Http;

internal static class TraceParentExtensions
{
    private const string TraceParentHeader = "traceparent";
    private const string W3CVersion = "00";
    private const string NotSampledFlags = "00";

    private static readonly Regex TraceParentFormat = new("^[0-9a-f]{2}-(?<traceId>[0-9a-f]{32})-[0-9a-f]{16}-[0-9a-f]{2}", RegexOptions.CultureInvariant);

    /// <summary>
    /// Adds a <c>traceparent</c> that the SDK originated: a new span of <paramref name="traceId"/> that nothing records.
    /// A <c>traceparent</c> already in the headers is kept.
    /// </summary>
    internal static void AddUnsampledTraceParent(this HttpHeaders headers, ActivityTraceId traceId)
    {
        if (headers.Contains(TraceParentHeader))
            return;

        headers.TryAddWithoutValidation(TraceParentHeader, $"{W3CVersion}-{traceId.ToHexString()}-{OriginatedTraceIds.NewSpanId().ToHexString()}-{NotSampledFlags}");
    }

    /// <summary>The trace id of the <c>traceparent</c> in <paramref name="headers"/>, or null when there is none in the W3C format.</summary>
    internal static string? TraceId(this HttpHeaders headers) =>
        // Stryker disable once Linq : TryGetValues succeeds only with at least one value, so First and FirstOrDefault agree
        headers.TryGetValues(TraceParentHeader, out var values) ? TraceIdOf(values.First()) : null;

    private static string? TraceIdOf(string traceParent)
    {
        var match = TraceParentFormat.Match(traceParent);
        return match.Success ? match.Groups["traceId"].Value : null;
    }
}
