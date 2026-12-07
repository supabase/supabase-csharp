using System;
using System.Net.Http;

namespace Supabase.Core.Http;

/// <summary>
/// Reads the trace id of the request that failed from the exception the SDK threw for it.
/// </summary>
public static class TraceIdExtensions
{
    private const string TraceIdKey = "Supabase.TraceId";

    /// <summary>
    /// The trace id of the W3C <c>traceparent</c> the failed request was sent with, originated by the SDK or forwarded from
    /// the active trace: 32 lowercase hexadecimal digits that find the request in the Supabase logs. Null when the request
    /// carried no <c>traceparent</c>, or the exception was not thrown for a request.
    /// </summary>
    /// <remarks>
    /// Works on the SDK's typed exceptions and on the transport exceptions, such as <see cref="HttpRequestException"/>,
    /// that some clients let through when no response arrived. For a retried request, it is the trace id the attempts share.
    /// </remarks>
    /// <param name="exception">An exception the SDK threw.</param>
    /// <returns>The trace id, or null when there is none.</returns>
    /// <example>
    /// <code><![CDATA[
    /// try
    /// {
    ///     await supabase.From<Todo>().Get();
    /// }
    /// catch (Exception e)
    /// {
    ///     logger.LogError(e, "Loading the todos failed, trace {TraceId}", e.GetTraceId());
    /// }
    /// ]]></code>
    /// </example>
    public static string? GetTraceId(this Exception exception) => exception.Data[TraceIdKey] as string;

    internal static TException WithTraceIdOf<TException>(this TException exception, HttpRequestMessage? request) where TException : Exception =>
        exception.WithTraceId(request?.Headers.TraceId());

    internal static TException WithTraceId<TException>(this TException exception, string? traceId) where TException : Exception
    {
        if (traceId is not null)
            exception.Data[TraceIdKey] = traceId;

        return exception;
    }
}
