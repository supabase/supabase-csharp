using System;
using System.Net.Http;
using Supabase.Core.Attributes;
using Supabase.Core.Http;

namespace Supabase.Storage.Exceptions;

public class SupabaseStorageException : Exception
{
    public SupabaseStorageException(string? message) : base(message) { }
    public SupabaseStorageException(string? message, Exception? innerException) : base(message, innerException) { }

    public HttpResponseMessage? Response { get; internal set; }

    public string? Content { get; internal set; }

    public int StatusCode { get; internal set; }

    /// <summary>
    /// The trace id of the W3C <c>traceparent</c> the failed request was sent with, originated by the SDK or forwarded
    /// from the active trace, to find the request in the Supabase logs. Null when the request carried no <c>traceparent</c>.
    /// </summary>
    public string? TraceId => this.GetTraceId();

    /// <summary>
    /// Gets the error code returned by the Storage service, if available.
    /// </summary>
    [ImplementedCapability("storage.errors.error_codes")]
    public string? Code { get; internal set; }

    public FailureHint.Reason Reason { get; private set; }

    public void AddReason() => this.Reason = FailureHint.DetectReason(this);

    internal void AddReason(FailureHint.Reason reason) => this.Reason = reason;
}
