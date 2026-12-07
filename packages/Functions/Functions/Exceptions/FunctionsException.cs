using System;
using System.Net.Http;
using Supabase.Core.Http;

namespace Supabase.Functions.Exceptions;

/// <summary>
/// An Exception thrown within <see cref="Functions"/>
/// </summary>
public class FunctionsException : Exception
{
    /// <inheritdoc />
    public FunctionsException(string? message) : base(message) { }

    /// <inheritdoc />
    public FunctionsException(string? message, Exception? innerException) : base(message, innerException) { }

    /// <summary>
    /// The Http Response
    /// </summary>
    public HttpResponseMessage? Response { get; internal set; }

    /// <summary>
    /// The Http response content
    /// </summary>
    public string? Content { get; internal set; }

    /// <summary>
    /// The Http Status code
    /// </summary>
    public int StatusCode { get; internal set; }

    /// <summary>
    /// The trace id of the W3C <c>traceparent</c> the failed request was sent with, originated by the SDK or forwarded
    /// from the active trace, to find the request in the Supabase logs. Null when the request carried no <c>traceparent</c>.
    /// </summary>
    public string? TraceId => this.GetTraceId();

    /// <summary>
    /// A parsed reason for a given failure
    /// </summary>
    public FailureHint.Reason Reason { get; internal set; }

    /// <summary>
    /// Attempts to detect a reason for this exception
    /// </summary>
    public void AddReason() => this.Reason = FailureHint.DetectReason(this);
}