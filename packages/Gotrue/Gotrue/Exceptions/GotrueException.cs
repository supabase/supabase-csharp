using System;
using System.Net.Http;
using Supabase.Core.Http;
namespace Supabase.Gotrue.Exceptions;

/// <summary>
/// Errors from the GoTrue server are wrapped by this exception
/// </summary>
public class GotrueException : Exception
{
    /// <summary>
    /// Creates an exception for a failed auth operation.
    /// </summary>
    /// <param name="message">Short description of the error source</param>
    public GotrueException(string? message) : base(message) { }
    /// <summary>
    /// Creates an exception for a failed auth operation, caused by <paramref name="innerException" />.
    /// </summary>
    /// <param name="message">Short description of the error source</param>
    /// <param name="innerException">The underlying exception</param>
    public GotrueException(string? message, Exception? innerException) : base(message, innerException) { }
    /// <summary>
    /// Creates an exception for a failed auth operation with a known <paramref name="reason" />.
    /// </summary>
    /// <param name="message">Short description of the error source</param>
    /// <param name="reason">Best effort attempt to detect the reason for the failure</param>
    public GotrueException(string? message, FailureHint.Reason reason) : base(message) => this.Reason = reason;
    /// <summary>
    /// Creates an exception for a failed auth operation with a known <paramref name="reason" />, caused by
    /// <paramref name="innerException" />.
    /// </summary>
    /// <param name="message">Short description of the error source</param>
    /// <param name="reason">Assigned reason</param>
    /// <param name="innerException">The underlying exception</param>
    public GotrueException(string message, FailureHint.Reason reason, Exception? innerException) : base(message, innerException) => this.Reason = reason;

    /// <summary>
    /// The HTTP response from the server
    /// </summary>
    public HttpResponseMessage? Response { get; internal set; }

    /// <summary>
    /// The content of the HTTP response from the server
    /// </summary>
    public string? Content { get; internal set; }

    /// <summary>
    /// The HTTP status code from the server
    /// </summary>
    public int StatusCode { get; internal set; }

    /// <summary>
    /// The trace id of the W3C <c>traceparent</c> the failed request was sent with, originated by the SDK or forwarded
    /// from the active trace, to find the request in the Supabase logs. Null when the request carried no <c>traceparent</c>.
    /// </summary>
    public string? TraceId => this.GetTraceId();

    /// <summary>
    /// The machine-readable error code returned by the GoTrue server (the response body's
    /// <c>error_code</c> field), for example <c>invalid_credentials</c> or <c>user_already_exists</c>.
    /// Null when the server did not return one. Prefer this over <see cref="Reason"/> when you need
    /// to branch on a specific server error, since it is stable and locale-independent.
    /// </summary>
    public string? ErrorCode { get; internal set; }

    /// <summary>
    /// Adds the best-effort reason for the failure
    /// </summary>
    public void AddReason()
    {
        this.ErrorCode = FailureHint.ParseErrorCode(this.Content);
        this.Reason = FailureHint.DetectReason(this);
    }

    /// <summary>
    /// Best guess at what caused the error from the server, see <see cref="FailureHint.Reason"/>
    /// </summary>
    public FailureHint.Reason Reason { get; private set; }
}
