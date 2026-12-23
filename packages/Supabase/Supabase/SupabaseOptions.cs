using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Attributes;
using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;
using Supabase.Realtime.Sockets;

namespace Supabase;

/// <summary>
/// Configures a <see cref="Client"/>: the options here are passed on to each of its sub-clients.
/// </summary>
public class SupabaseOptions
{
    /// <summary>
    /// The database schema that Database requests target, unless a model's <c>Table</c> attribute names another.
    /// Defaults to <c>public</c>.
    /// </summary>
    public string Schema = "public";

    /// <summary>
    /// Whether the Auth client refreshes the session before its access token expires. Defaults to true.
    /// </summary>
    public bool AutoRefreshToken { get; set; } = true;

    /// <summary>
    /// The OAuth flow type <see cref="Client.Auth"/> uses when a call's own options leave it unset. Defaults to
    /// <see cref="Constants.OAuthFlowType.Implicit"/>; PKCE is recommended for mobile and server-side applications.
    /// A flow type set on a call's options (such as <see cref="SignInOptions.FlowType"/>) wins over it. Passed to
    /// Auth as <see cref="Gotrue.ClientOptions.FlowType"/>.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// var client = new Supabase.Client(url, key, new SupabaseOptions { AuthFlowType = OAuthFlowType.PKCE });
    /// var state = await client.Auth.SignIn(Provider.Github);
    /// var session = await client.Auth.ExchangeCodeForSession(state.PKCEVerifier!, codeFromCallback);
    /// ]]></code>
    /// </example>
    [ImplementedCapability("client.authentication_integration.oauth_flow_type")]
    public Constants.OAuthFlowType AuthFlowType { get; set; } = Constants.OAuthFlowType.Implicit;

    /// <summary>
    /// Whether <see cref="Client.InitializeAsync"/> connects Realtime. Defaults to false.
    /// </summary>
    public bool AutoConnectRealtime { get; set; }

    /// <summary>
    /// Where Gotrue persists the session. Defaults to <see cref="SessionPersistence.Disabled"/>: nothing is
    /// persisted and the session lives only in memory for the lifetime of the client instance. Supply your own
    /// <see cref="IGotrueSessionPersistence{TSession}"/> to persist it.
    /// </summary>
    [ImplementedCapability("client.session_management.custom_storage")]
    [ImplementedCapability("client.session_management.persist_session")]
    public IGotrueSessionPersistence<Session> SessionHandler { get; set; } = SessionPersistence.Disabled;

    /// <summary>
    /// Authenticates the client through a third-party auth provider (e.g. Clerk, Auth0, Firebase, Cognito) instead
    /// of Supabase Auth. The callback returns the provider's current JWT, or null when no user is signed in.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It is awaited before every Database, Storage and Edge Functions request, and the token it returns is sent as
    /// <c>Authorization: Bearer</c>. Realtime asks it for the token on connect and on every heartbeat. A null token
    /// sends the request with the project API key, as when no user is signed in. A callback that throws fails the
    /// request that called it with the same exception; the client never falls back to the API key.
    /// </para>
    /// <para>
    /// The client then builds no Supabase Auth client: <see cref="Client.Auth"/> and <see cref="Client.AdminAuth"/>
    /// throw <see cref="InvalidOperationException"/>, so resolving the Auth client from dependency injection throws
    /// too. <see cref="Client.InitializeAsync"/> restores no session and only connects Realtime when
    /// <see cref="AutoConnectRealtime"/> is set. <see cref="SessionHandler"/>, <see cref="AutoRefreshToken"/> and
    /// <see cref="AuthFlowType"/> are ignored. The project must be configured to trust the provider's JWTs.
    /// </para>
    /// <para>
    /// Only the <see cref="Client(string, string?, SupabaseOptions?)"/> constructor reads it: the constructor that
    /// takes ready-made sub-clients and <see cref="StatelessClient"/> ignore it. It cannot be combined with an
    /// <c>Authorization</c> entry in <see cref="Headers"/>.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code><![CDATA[
    /// var client = new Supabase.Client(url, publishableKey, new SupabaseOptions
    /// {
    ///     ThirdPartyAccessToken = cancellationToken => clerk.GetTokenAsync(cancellationToken)
    /// });
    /// var todos = await client.From<Todo>().Get();
    /// ]]></code>
    /// </example>
    [ImplementedCapability("client.authentication_integration.third_party_auth")]
    public Func<CancellationToken, Task<string?>>? ThirdPartyAccessToken { get; set; }

    /// <summary>
    /// Headers sent with the requests of every sub-client. An <c>Authorization</c> entry replaces the signed-in user's
    /// access token.
    /// </summary>
    [ImplementedCapability("client.request_configuration.global_headers")]
    public Dictionary<string, string> Headers = new();

    /// <summary>
    /// Options passed to the Storage client, combined with <see cref="HttpClient"/>, <see cref="Proxy"/>,
    /// <see cref="TracePropagation"/>, <see cref="TimeProvider"/> and <see cref="LoggerFactory"/>.
    /// </summary>
    public Storage.ClientOptions StorageClientOptions { get; set; } = new();

    /// <summary>
    /// Whether the Postgrest client sends a read again after a transient failure. Defaults to
    /// <see cref="Supabase.Postgrest.RetryTransientFailures.AutoRetry.Enabled"/>; see <see cref="Supabase.Postgrest.ClientOptions.AutoRetry"/>.
    /// </summary>
    public Supabase.Postgrest.RetryTransientFailures.AutoRetry PostgrestAutoRetry { get; set; } = Supabase.Postgrest.RetryTransientFailures.AutoRetry.Enabled;

    /// <summary>
    /// Retry policy passed to the Postgrest client, writes included. Default (no retries) leaves retries to
    /// <see cref="PostgrestAutoRetry"/>.
    /// </summary>
    [Obsolete("Retries follow a fixed rule that never retries a write after a transient failure. Favor PostgrestAutoRetry instead. This member will be removed in v9.")]
    public Supabase.Core.Http.RetryOptions PostgrestRetry
    {
        get => this.postgrestRetry;
        set
        {
            this.postgrestRetry = value;
            this.ApplyPostgrestRetry = postgrest => postgrest.Retry = value;
        }
    }

    private Supabase.Core.Http.RetryOptions postgrestRetry = new();

    /// <summary>
    /// Hands the policy a caller assigned to <see cref="PostgrestRetry"/> to the Postgrest client's options, and does
    /// nothing when none was assigned.
    /// </summary>
    internal Action<Postgrest.ClientOptions> ApplyPostgrestRetry { get; private set; } = _ => { };

    /// <summary>
    /// Timeout passed to the Postgrest client. Defaults to none.
    /// </summary>
    public TimeSpan? PostgrestTimeout { get; set; }

    /// <summary>
    /// Retry policy passed to the Auth client. Defaults to no retries.
    /// </summary>
    public Supabase.Core.Http.RetryOptions GotrueRetry { get; set; } = new();

    /// <summary>
    /// Retry policy passed to the Functions client. Defaults to no retries.
    /// </summary>
    public Supabase.Core.Http.RetryOptions FunctionsRetry { get; set; } = new();

    /// <summary>
    /// The HttpClient every Database, Auth, Storage and Edge Functions request is sent through. The SDK sets the
    /// <c>apikey</c> and <c>Authorization</c> headers on each request and never changes the client, so one client can
    /// serve several Supabase clients. When null, each sub-client builds and owns its own. Realtime broadcasts over
    /// HTTP use it too, the WebSocket does not (see <see cref="WebSocketFactory"/>).
    /// </summary>
    /// <remarks>
    /// Storage uses this client for requests, uploads and downloads alike, unless
    /// <see cref="StorageClientOptions"/> names a client for one of them. The client's own
    /// <see cref="System.Net.Http.HttpClient.Timeout"/> then governs uploads and downloads, so set it to
    /// <see cref="System.Threading.Timeout.InfiniteTimeSpan"/> when you transfer large files.
    /// If it follows redirects, the <c>apikey</c> header goes to the host a redirect points to. Set
    /// <see cref="System.Net.Http.HttpClientHandler.AllowAutoRedirect"/> to false on its handler to prevent that.
    /// </remarks>
    /// <example>
    /// <code><![CDATA[
    /// var http = new HttpClient(new MyLoggingHandler());
    /// var client = new Supabase.Client(url, key, new SupabaseOptions { HttpClient = http });
    /// ]]></code>
    /// </example>
    [ImplementedCapability("client.request_configuration.custom_http_client")]
    public HttpClient? HttpClient { get; set; }

    /// <summary>
    /// A proxy shared by the Auth, Postgrest, Storage and Functions clients and by Realtime's HTTP broadcasts.
    /// Only used when <see cref="HttpClient"/> is not supplied. The Realtime WebSocket does not use it.
    /// A proxy set in <see cref="StorageClientOptions"/> takes precedence for Storage.
    /// </summary>
    public IWebProxy? Proxy { get; set; }

    /// <summary>
    /// Builds the WebSocket transport the Realtime client connects through. Left null, the default
    /// <see cref="System.Net.WebSockets.ClientWebSocket"/>-backed transport is used.
    /// </summary>
    public IWebSocketFactory? WebSocketFactory { get; set; }

    /// <summary>
    /// Whether the SDK adds trace context (<c>traceparent</c>, <c>tracestate</c>, <c>baggage</c>) to each request it
    /// sends: the current activity's, or a new unsampled <c>traceparent</c> when there is none, so the Supabase logs of every
    /// request carry a trace id. Defaults to <see cref="Supabase.Core.Http.TracePropagation.Enabled"/>;
    /// <see cref="Supabase.Core.Http.TracePropagation.ForwardOnly"/> forwards the current activity's but originates none, and
    /// <see cref="Supabase.Core.Http.TracePropagation.Disabled"/> stops the SDK from injecting it. The .NET runtime's own
    /// injection is controlled through <see cref="System.Diagnostics.DistributedContextPropagator.Current"/>. Passed to the
    /// Auth, Database, Storage and Edge Functions clients and to Realtime broadcasts over HTTP; the Realtime WebSocket carries
    /// no trace context. The exception thrown
    /// for a failed request carries the trace id it was sent with: read it with
    /// <see cref="Supabase.Core.Http.TraceIdExtensions.GetTraceId"/>.
    /// </summary>
    /// <example>
    /// <code><![CDATA[
    /// using var activity = source.StartActivity("checkout");
    /// try
    /// {
    ///     await client.From<Order>().Get();
    /// }
    /// catch (PostgrestException e)
    /// {
    ///     logger.LogError(e, "Loading the orders failed, trace {TraceId}", e.TraceId);
    /// }
    /// ]]></code>
    /// </example>
    [ImplementedCapability("client.observability.trace_propagation")]
    [ImplementedCapability("client.observability.trace_origination")]
    public Supabase.Core.Http.TracePropagation TracePropagation { get; set; } = Supabase.Core.Http.TracePropagation.Enabled;

    /// <summary>
    /// The clock every sub-client's timers, delays and timeouts wait on: the Auth refresh timer, retry backoff, the
    /// Database and Edge Functions request timeouts, and the Realtime heartbeat, push timeouts, channel rejoin, reconnect
    /// and disconnect delays. Defaults to <see cref="System.TimeProvider.System"/>; supply another provider to run them
    /// from a host's own timers, such as a frame loop where OS timers never fire. When set, it replaces the
    /// <see cref="StorageClientOptions"/> clock.
    /// </summary>
    /// <remarks>
    /// Whether a session is due for refresh is still measured against the system clock, as is the HTTP timeout of Storage.
    /// </remarks>
    /// <example>
    /// <code><![CDATA[
    /// var client = new Supabase.Client(url, key, new SupabaseOptions { TimeProvider = frameLoopClock });
    /// ]]></code>
    /// </example>
    public TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    /// <summary>
    /// Receives the diagnostics of every sub-client: request outcomes with timing and retry decisions at
    /// <c>Debug</c>, and failures of background work (token refresh, session persistence, Realtime reconnection) at
    /// <c>Warning</c>. Each sub-client logs under its own category (<c>supabase.gotrue</c>, <c>supabase.postgrest</c>,
    /// <c>supabase.storage</c>, <c>supabase.functions</c>, <c>supabase.realtime</c>). Left null, the SDK logs nothing.
    /// </summary>
    /// <remarks>
    /// Credentials, tokens, request and response bodies, query strings and header values are never logged. A logger that
    /// throws never changes the outcome of a call. Storage uploads and downloads and Realtime's HTTP broadcast are not logged.
    /// </remarks>
    /// <example>
    /// <code><![CDATA[
    /// var client = new Supabase.Client(url, key, new SupabaseOptions { LoggerFactory = loggerFactory });
    /// ]]></code>
    /// </example>
    [ImplementedCapability("client.observability.diagnostic_logging")]
    public Microsoft.Extensions.Logging.ILoggerFactory? LoggerFactory { get; set; }

    internal Microsoft.Extensions.Logging.ILogger? LoggerFor(string category) => this.LoggerFactory?.CreateLogger(category);

    /// <summary>
    /// The format of the Auth URL, where <c>{0}</c> is the project URL. Defaults to <c>{0}/auth/v1</c>.
    /// </summary>
    public string AuthUrlFormat { get; set; } = "{0}/auth/v1";

    /// <summary>
    /// The format of the Database URL, where <c>{0}</c> is the project URL. Defaults to <c>{0}/rest/v1</c>.
    /// </summary>
    public string RestUrlFormat { get; set; } = "{0}/rest/v1";

    /// <summary>
    /// The format of the Realtime URL, where <c>{0}</c> is the project URL. Defaults to <c>{0}/realtime/v1</c>; the
    /// client turns <c>http</c> into <c>ws</c>.
    /// </summary>
    public string RealtimeUrlFormat { get; set; } = "{0}/realtime/v1";

    /// <summary>
    /// The format of the Storage URL, where <c>{0}</c> is the project URL. Defaults to <c>{0}/storage/v1</c>.
    /// </summary>
    public string StorageUrlFormat { get; set; } = "{0}/storage/v1";

    /// <summary>
    /// The format of the Edge Functions URL, where <c>{0}</c> is the project URL. Defaults to <c>{0}/functions/v1</c>.
    /// <see cref="Client"/> does not use it for a hosted project (<c>supabase.co</c>), whose functions it calls on
    /// <c>{ref}.functions.supabase.co</c>.
    /// </summary>
    public string FunctionsUrlFormat { get; set; } = "{0}/functions/v1";
}
