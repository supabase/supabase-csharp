using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Attributes;
using Supabase.Core.Http;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.RetryTransientFailures;
#pragma warning disable CS1591
namespace Supabase.Postgrest;


/// <summary>
/// The configuration of a <see cref="Client"/>: schema, headers, authentication, retries, timeout and transport.
/// </summary>
public class ClientOptions
{
    /// <summary>
    /// The schema requests target, sent as the <c>Accept-Profile</c> or <c>Content-Profile</c> header. Defaults to
    /// <c>public</c>. A table's <see cref="Attributes.TableAttribute.Schema"/> and <see cref="Interfaces.IPostgrestClient.WithSchema"/>
    /// override it.
    /// </summary>
    public string Schema { get; set; } = "public";

    /// <summary>
    /// Date and time parsing styles. Kept for compatibility: the client does not read it.
    /// </summary>
    public readonly DateTimeStyles DateTimeStyles = DateTimeStyles.AdjustToUniversal;

    /// <summary>
    /// A round-trip date and time format string. Kept for compatibility: the client does not read it.
    /// </summary>
    public const string DATE_TIME_FORMAT = "yyyy'-'MM'-'dd'T'HH':'mm':'ss.FFFFFFK";

    /// <summary>
    /// When true, enum properties without their own `[JsonConverter]` attribute are serialized by
    /// name (e.g. "OffDisplay") instead of their underlying integer value. Enable this if your enum
    /// properties map to native PostgreSQL `enum` columns. Leave disabled (default) if any of your
    /// enum properties map to `integer`/`smallint` columns, since enabling this would send a string
    /// to a numeric column and PostgREST would reject the request.
    /// </summary>
    public bool SerializeEnumsAsStrings { get; set; }

    /// <summary>
    /// Headers sent with every request, such as <c>apikey</c>. A header the client sets itself for a request replaces the one
    /// given here, except <c>Prefer</c>: its preferences are sent first, then the ones the request sets, so PostgREST honors
    /// the caller's on a conflict. <c>Get</c> and <c>Count</c> on a function call send only their count preference.
    /// </summary>
    public Dictionary<string, string> Headers { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// Supplies the access token sent as <c>Authorization: Bearer</c>, replacing any Authorization header.
    /// Awaited before every request; a null token leaves the headers unchanged.
    /// </summary>
    /// <remarks>
    /// When PostgREST rejects a token it supplied with <c>401</c>, it is awaited again and the request, a write included, is sent
    /// again at once with the new token. Each renewal spends one of the request's retries (see <see cref="AutoRetry"/>), at most
    /// three, so none happens when retries are disabled. When it supplies no token on renewal, or the retries are spent, the
    /// request fails with the last <c>401</c>; when it throws, the request fails with that exception.
    /// </remarks>
    public Func<CancellationToken, Task<string?>>? RetrieveAccessToken { get; set; }

    /// <summary>
    /// Query parameters added to the URL of every table request.
    /// </summary>
    public Dictionary<string, string> QueryParams { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// Whether reads that fail transiently are sent again. Defaults to <see cref="RetryTransientFailures.AutoRetry.Enabled"/>:
    /// a <c>GET</c> or <c>HEAD</c> that fails with a network error, a timed-out attempt, or status 503 or 520 gets up to three
    /// retries, each carrying <c>X-Retry-Count</c>. A transient failure never sends a write again; renewing a rejected access
    /// token can, which is safe because PostgREST rejects the token before it runs the query (see <see cref="RetrieveAccessToken"/>).
    /// <see cref="RetryTransientFailures.AutoRetry.Disabled"/> turns off both. <see cref="IPostgrestTable{TModel}.Retry"/>
    /// overrides it for one request.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// var client = new Client(restUrl, new ClientOptions { AutoRetry = AutoRetry.Disabled });
    /// ]]></code>
    /// </example>
    [ImplementedCapability("database.configuration.auto_retry")]
    public AutoRetry AutoRetry { get; set; } = AutoRetry.Enabled;

    /// <summary>
    /// Retry policy applied to each request, writes included. Default (<see cref="RetryOptions.MaxRetries"/> 0) leaves retries
    /// to <see cref="AutoRetry"/>; a policy that allows a retry replaces that rule unless retries are disabled.
    /// </summary>
    [Obsolete("Retries follow a fixed rule that never retries a write after a transient failure. Favor AutoRetry instead. This member will be removed in v9.")]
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
    /// The clock the retry backoff and <see cref="Timeout"/> wait on. Defaults to <see cref="System.TimeProvider.System"/>;
    /// supply another provider to run them from a host's own timers, such as a frame loop where OS timers never fire.
    /// </summary>
    public TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    /// <summary>
    /// Fails a request that runs longer than this, retries included, with a TaskCanceledException.
    /// The HttpClient timeout, 100 seconds by default, still applies.
    /// </summary>
    [ImplementedCapability("database.configuration.request_timeout")]
    public TimeSpan? Timeout { get; set; }

    /// <summary>An HttpClient to send requests through. When null, the client builds and owns its own.</summary>
    public HttpClient? HttpClient { get; set; }

    /// <summary>A proxy to route requests through. Only used when <see cref="HttpClient"/> is not supplied.</summary>
    public IWebProxy? Proxy { get; set; }

    internal string? FixedAccessToken { get; set; }

    internal bool IsSchemaScoped { get; private set; }

    internal ClientOptions ScopedTo(string schema)
    {
        var scoped = this.Targeting(schema);
        scoped.IsSchemaScoped = true;
        return scoped;
    }

    internal ClientOptions ForTableIn(string? tableSchema) =>
        this.IsSchemaScoped || string.IsNullOrEmpty(tableSchema) ? this : this.Targeting(tableSchema!);

    private ClientOptions Targeting(string schema)
    {
        var copy = this.Copy();
        copy.Schema = schema;
        return copy;
    }

    internal ClientOptions Copy()
    {
        var copy = (ClientOptions) this.MemberwiseClone();
        copy.Headers = new Dictionary<string, string>(this.Headers, this.Headers.Comparer);
        copy.QueryParams = new Dictionary<string, string>(this.QueryParams, this.QueryParams.Comparer);
        return copy;
    }
}
