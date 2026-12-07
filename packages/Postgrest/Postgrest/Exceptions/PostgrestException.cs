using System;
using System.Net.Http;
using Supabase.Core.Http;
namespace Supabase.Postgrest.Exceptions;

/// <summary>
/// Errors from Postgrest are wrapped by this exception
/// </summary>
public class PostgrestException : Exception
{
    /// <inheritdoc />
    public PostgrestException(string? message) : base(message) { }
    /// <inheritdoc />
    public PostgrestException(string? message, Exception? innerException) : base(message, innerException) { }

    /// <summary>
    /// The response object from Postgrest
    /// </summary>
    public HttpResponseMessage? Response { get; internal set; }

    /// <summary>
    /// The content of the response object from Postgrest
    /// </summary>
    public string? Content { get; internal set; }

    /// <summary>
    /// The HTTP status code of the response object from Postgrest
    /// </summary>
    public int StatusCode { get; internal set; }

    /// <summary>
    /// The trace id of the W3C <c>traceparent</c> the failed request was sent with, originated by the SDK or forwarded
    /// from the active trace, to find the request in the Supabase logs. Null when the request carried no <c>traceparent</c>.
    /// </summary>
    public string? TraceId => this.GetTraceId();

    /// <summary>
    /// Postgres client's best effort at decoding the error from the GoTrue server.
    /// </summary>
    public FailureHint.Reason Reason { get; internal set; }

    /// <summary>
    /// Attempts to decode the error from the GoTrue server.
    /// </summary>
    public void AddReason() => this.Reason = FailureHint.DetectReason(this);
}
