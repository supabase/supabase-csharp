using System;
using System.Net.Http;
using Supabase.Core.Http;
namespace Supabase.Postgrest.Exceptions;

/// <summary>
/// A failure PostgREST answered with, or a request the SDK refused before sending. <see cref="Reason"/> holds the cause
/// when it is known.
/// </summary>
/// <example>
/// <code><![CDATA[
/// try
/// {
///     await client.Table<User>().Insert(user);
/// }
/// catch (PostgrestException e) when (e.Reason == FailureHint.Reason.UniquenessViolation)
/// {
///     Console.WriteLine($"{user.Username} is taken.");
/// }
/// ]]></code>
/// </example>
public class PostgrestException : Exception
{
    /// <summary>
    /// Creates an exception with a message.
    /// </summary>
    /// <param name="message">What failed, or the body PostgREST answered with.</param>
    public PostgrestException(string? message) : base(message) { }
    /// <summary>
    /// Creates an exception with a message and the exception that caused it.
    /// </summary>
    /// <param name="message">What failed, or the body PostgREST answered with.</param>
    /// <param name="innerException">The exception that caused this one.</param>
    public PostgrestException(string? message, Exception? innerException) : base(message, innerException) { }

    /// <summary>
    /// The response PostgREST answered with, or null when the SDK refused the request before sending it.
    /// </summary>
    public HttpResponseMessage? Response { get; internal set; }

    /// <summary>
    /// The body of the response, usually a JSON error with <c>code</c>, <c>message</c>, <c>details</c> and <c>hint</c>.
    /// </summary>
    public string? Content { get; internal set; }

    /// <summary>
    /// The HTTP status code of the response, or 0 when there was none.
    /// </summary>
    public int StatusCode { get; internal set; }

    /// <summary>
    /// The trace id of the W3C <c>traceparent</c> the failed request was sent with, originated by the SDK or forwarded
    /// from the active trace, to find the request in the Supabase logs. Null when the request carried no <c>traceparent</c>.
    /// </summary>
    public string? TraceId => this.GetTraceId();

    /// <summary>
    /// The cause of the failure, read from the status code and error code PostgREST answered with, or set by the SDK
    /// for a request it refused. <see cref="FailureHint.Reason.Unknown"/> when no known cause matches.
    /// </summary>
    public FailureHint.Reason Reason { get; internal set; }

    /// <summary>
    /// Sets <see cref="Reason"/> from <see cref="StatusCode"/> and <see cref="Content"/>, with <see cref="FailureHint.DetectReason"/>.
    /// </summary>
    public void AddReason() => this.Reason = FailureHint.DetectReason(this);
}
