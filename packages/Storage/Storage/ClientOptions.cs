using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Attributes;
using Supabase.Core.Http;
using Supabase.Storage.FileBuckets.ResumableUpload;

namespace Supabase.Storage;

/// <summary>
/// The settings of a Storage <see cref="Client"/>.
/// </summary>
public class ClientOptions
{
    /// <summary>
    /// How long an upload may take before it times out. Defaults to no timeout. Applies only when <see cref="HttpUploadClient"/> is null.
    /// See <see cref="HttpClient.Timeout"/>.
    /// </summary>
    public TimeSpan HttpUploadTimeout = Timeout.InfiniteTimeSpan;

    /// <summary>
    /// How long a download may take before it times out. Defaults to no timeout. Applies only when <see cref="HttpDownloadClient"/> is null.
    /// See <see cref="HttpClient.Timeout"/>.
    /// </summary>
    public TimeSpan HttpDownloadTimeout = Timeout.InfiniteTimeSpan;

    /// <summary>
    /// How long any other request may take before it times out. Defaults to 100 seconds. Applies only when <see cref="HttpRequestClient"/> is null.
    /// See <see cref="HttpClient.Timeout"/>.
    /// </summary>
    public TimeSpan HttpRequestTimeout = TimeSpan.FromSeconds(100);

    /// <summary>An HttpClient to send metadata/API requests (list, create, delete, sign, etc.) through. When null, the client builds and owns its own, honoring <see cref="HttpRequestTimeout"/>.</summary>
    public HttpClient? HttpRequestClient { get; set; }

    /// <summary>An HttpClient to send file uploads through. When null, the client builds and owns its own, honoring <see cref="HttpUploadTimeout"/>.</summary>
    public HttpClient? HttpUploadClient { get; set; }

    /// <summary>An HttpClient to send file downloads through. When null, the client builds and owns its own, honoring <see cref="HttpDownloadTimeout"/>.</summary>
    public HttpClient? HttpDownloadClient { get; set; }

    /// <summary>A proxy to route requests through. Only applies to clients this options object builds itself (i.e. when the corresponding HttpXClient above is not supplied).</summary>
    public IWebProxy? Proxy { get; set; }

    /// <summary>
    /// Supplies the access token sent as <c>Authorization: Bearer</c>, replacing any Authorization header.
    /// Awaited before every request; a null token leaves the headers unchanged. Uploads to a signed URL
    /// keep the URL's own token.
    /// </summary>
    public Func<CancellationToken, Task<string?>>? RetrieveAccessToken { get; set; }

    /// <summary>
    /// How many times a read (a <c>GET</c>, a <c>HEAD</c> or a file listing) that fails transiently is sent, the first attempt
    /// included. Defaults to 3; 1 or less sends every request once. Transient means a network failure, a timeout, a
    /// server-side status such as <c>503</c>, or a <c>429</c> that carries <c>Retry-After</c>. A request that changes
    /// something is always sent once.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// var storage = new Client(storageUrl, new ClientOptions { MaxAttempts = 1 });
    /// ]]></code>
    /// </example>
    [ImplementedCapability("storage.configuration.auto_retry")]
    public int MaxAttempts { get; set; } = 3;

    /// <summary>
    /// Retry policy that, when it allows a retry, replaces the <see cref="MaxAttempts"/> rule for every request, writes included.
    /// </summary>
    [Obsolete("Retries follow a fixed rule that never retries a write. Favor MaxAttempts instead. This member will be removed in v9.")]
    public RetryOptions Retry
    {
        get => this.LegacyRetry;
        set => this.LegacyRetry = value;
    }

    internal RetryOptions LegacyRetry { get; set; } = new RetryOptions();

    /// <summary>
    /// Whether the SDK adds trace context (<c>traceparent</c>, <c>tracestate</c>, <c>baggage</c>) to each
    /// request: the current activity's, or a new unsampled <c>traceparent</c> when there is none. Defaults to
    /// <see cref="TracePropagation.Enabled"/>. <see cref="TracePropagation.Disabled"/> stops the SDK from injecting it; the .NET runtime's own injection is controlled through
    /// <see cref="System.Diagnostics.DistributedContextPropagator.Current"/>.
    /// </summary>
    public TracePropagation TracePropagation { get; set; } = TracePropagation.Enabled;

    /// <summary>
    /// Receives the diagnostics of this client: request outcomes and retry decisions at <c>Debug</c>, and failures of work that
    /// runs in the background at <c>Warning</c>. Left null, the client logs nothing. Never carries credentials, tokens, bodies,
    /// query strings or header values.
    /// </summary>
    public Microsoft.Extensions.Logging.ILogger? Logger { get; set; }

    /// <summary>
    /// The clock the retry backoff waits on. Defaults to <see cref="System.TimeProvider.System"/>; supply another provider to
    /// run it from a host's own timers, such as a frame loop where OS timers never fire. The HTTP timeouts belong to the
    /// <see cref="HttpClient"/> and keep running on the system clock.
    /// </summary>
    public TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    /// <summary>
    /// Where the records of unfinished resumable uploads are kept. When null, they go to a per-user directory, or stay in memory
    /// when that directory cannot be written, in which case an upload survives pause and resume but not a restart of the process.
    /// </summary>
    public IResumableUploadStore? ResumableUploadStore { get; set; }
}
