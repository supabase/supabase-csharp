using System;
using System.Net.Http;
using Supabase.Core.Attributes;
using Supabase.Core.Http;

namespace Supabase.Storage.Exceptions;

/// <summary>
/// The failure of a Storage request: the service rejected it, or its answer could not be read.
/// </summary>
public class SupabaseStorageException : Exception
{
    /// <summary>
    /// Creates the exception with a message.
    /// </summary>
    /// <param name="message">What went wrong.</param>
    public SupabaseStorageException(string? message) : base(message) { }
    /// <summary>
    /// Creates the exception with a message and the exception that caused it.
    /// </summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The exception that caused this one.</param>
    public SupabaseStorageException(string? message, Exception? innerException) : base(message, innerException) { }

    /// <summary>
    /// The HTTP response of the failed request. Null when no response arrived.
    /// </summary>
    public HttpResponseMessage? Response { get; internal set; }

    /// <summary>
    /// The body of the failed response. Null when no response arrived.
    /// </summary>
    public string? Content { get; internal set; }

    /// <summary>
    /// The HTTP status code of the failure: the one the error body reports, or else the one of the response. 0 when no response arrived.
    /// </summary>
    public int StatusCode { get; internal set; }

    /// <summary>
    /// The trace id of the W3C <c>traceparent</c> the failed request was sent with, originated by the SDK or forwarded
    /// from the active trace, to find the request in the Supabase logs. Null when the request carried no <c>traceparent</c>.
    /// </summary>
    public string? TraceId => this.GetTraceId();

    /// <summary>
    /// The error code the Storage service returned, such as <c>NoSuchKey</c>. Null when it returned none.
    /// </summary>
    [ImplementedCapability("storage.errors.error_codes")]
    public string? Code { get; internal set; }

    /// <summary>
    /// A coarse classification of the failure to branch on.
    /// </summary>
    public FailureHint.Reason Reason { get; private set; }

    /// <summary>
    /// Sets <see cref="Reason"/> from <see cref="StatusCode"/> and <see cref="Content"/>, as <see cref="FailureHint.DetectReason"/> classifies them.
    /// </summary>
    public void AddReason() => this.Reason = FailureHint.DetectReason(this);

    internal void AddReason(FailureHint.Reason reason) => this.Reason = reason;
}
