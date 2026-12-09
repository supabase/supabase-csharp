using System;
using System.Net.Http;
using Supabase.Core.Http;

namespace Supabase.Functions.Exceptions;

/// <summary>
/// Thrown when a function returns a non-success status code, or the Edge Functions relay returns an error in its place.
/// </summary>
public class FunctionsException : Exception
{
    /// <summary>
    /// Creates an exception with a message.
    /// </summary>
    /// <param name="message">The error message.</param>
    public FunctionsException(string? message) : base(message) { }

    /// <summary>
    /// Creates an exception with a message and the exception that caused it.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The exception that caused this one.</param>
    public FunctionsException(string? message, Exception? innerException) : base(message, innerException) { }

    /// <summary>
    /// The HTTP response of the failed invocation.
    /// </summary>
    public HttpResponseMessage? Response { get; internal set; }

    /// <summary>
    /// The response body of the failed invocation.
    /// </summary>
    public string? Content { get; internal set; }

    /// <summary>
    /// The HTTP status code of the failed invocation.
    /// </summary>
    public int StatusCode { get; internal set; }

    /// <summary>
    /// The trace id of the W3C <c>traceparent</c> the failed request was sent with, originated by the SDK or forwarded
    /// from the active trace, to find the request in the Supabase logs. Null when the request carried no <c>traceparent</c>.
    /// </summary>
    public string? TraceId => this.GetTraceId();

    /// <summary>
    /// Why the invocation failed, as detected by <see cref="FailureHint.DetectReason"/>.
    /// </summary>
    public FailureHint.Reason Reason { get; internal set; }

    /// <summary>
    /// Sets <see cref="Reason"/> from the status code and body of this exception.
    /// </summary>
    public void AddReason() => this.Reason = FailureHint.DetectReason(this);
}