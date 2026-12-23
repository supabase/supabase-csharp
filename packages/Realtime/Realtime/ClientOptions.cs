using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Attributes;
using Supabase.Postgrest.Interfaces;
using Supabase.Realtime.Socket;
using Supabase.Realtime.Sockets;

namespace Supabase.Realtime;

/// <summary>
/// Options used when initializing a <see cref="Client"/>
/// </summary>
public class ClientOptions
{
    private static readonly ThreadLocal<Random> RandomProvider = new(() => new Random(Guid.NewGuid().GetHashCode()));

    /// <summary>
    /// Encodes an outgoing message and passes the text to the callback. Left null, the client sets a JSON encoder.
    /// </summary>
    public Action<object, Action<string>>? Encode { get; set; }

    /// <summary>
    /// Decodes an incoming message and passes the result to the callback. Left null, the client sets a JSON decoder.
    /// </summary>
    public Action<string, Action<SocketResponse?>>? Decode { get; set; }

    /// <summary>
    /// Not used: the client always connects to the <c>websocket</c> path.
    /// </summary>
    public string Transport { get; set; } = Constants.TransportWebsocket;

    /// <summary>
    /// How long an HTTP broadcast waits for the server. Each push takes its own timeout. Defaults to 10 seconds.
    /// </summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromMilliseconds(Constants.DefaultTimeout);

    /// <summary>
    /// Not used: the client does not limit how many events it sends per second.
    /// </summary>
    public int EventsPerSecond { get; set; } = 10;

    /// <summary>
    /// How often the socket sends a heartbeat. Defaults to 20 seconds.
    /// </summary>
    [ImplementedCapability("realtime.configuration.heartbeat_interval")]
    public TimeSpan HeartbeatInterval { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>
    /// The version of the Realtime protocol the client speaks. <see cref="Supabase.Realtime.ProtocolVersion.V2"/>
    /// carries a broadcast whose payload is bytes, sent with <see cref="Interfaces.IRealtimeBroadcast.SendBinary"/>
    /// and read from <see cref="Models.BaseBroadcast.BinaryPayload"/>. Defaults to
    /// <see cref="Supabase.Realtime.ProtocolVersion.V1"/>.
    /// </summary>
    [ImplementedCapability("realtime.configuration.binary_protocol")]
    public ProtocolVersion ProtocolVersion { get; set; } = ProtocolVersion.V1;

    /// <summary>
    /// How long <c>ProbeConnection</c> waits for the heartbeat reply before the socket reconnects. Defaults to 5 seconds.
    /// </summary>
    public TimeSpan ProbeTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// When set, the socket disconnects once the last channel has been closed for this long, and the next
    /// <c>Subscribe</c> connects again. Left null, the socket stays open.
    /// </summary>
    [PartialCapability("realtime.configuration.deferred_disconnect", "Opt-in: null by default, so the socket stays open. Closing an idle socket by default is a breaking change planned for 9.0.0.")]
    public TimeSpan? DisconnectOnEmptyChannelsAfter { get; set; }

    /// <summary>
    /// The delay before the next reconnect attempt after one failed, given the attempt number starting at 1. Defaults
    /// to a random delay of up to 1, 2, 4, 8 and 16 seconds for the first attempts, then up to 30 seconds.
    /// </summary>
    [ImplementedCapability("realtime.configuration.reconnect_backoff")]
    public Func<int, TimeSpan> ReconnectAfterInterval { get; set; } = attempt =>
        TimeSpan.FromSeconds(RandomProvider.Value!.NextDouble() * Math.Min(30, Math.Pow(2, attempt - 1)));

    /// <summary>
    /// Whether the client watches the platform's network monitor and, when the network comes back, reconnects without
    /// waiting out the rest of the reconnect delay. Has no effect on a runtime without that monitor. Defaults to true.
    /// </summary>
    [ImplementedCapability("realtime.configuration.network_path_wake", "NetworkChange.NetworkAddressChanged is the monitor; the option has no effect on a runtime that does not support it.")]
    public bool MonitorsNetworkPath { get; set; } = true;

    /// <summary>
    /// Headers sent when the socket connects and with each HTTP broadcast. They take precedence over headers from
    /// <c>GetHeaders</c>. The API key is left out when the socket connects, because the URL carries it.
    /// </summary>
    public readonly Dictionary<string, string> Headers = new();

    /// <summary>
    /// The access token and API key sent in the query string when the socket connects. The API key is also sent with
    /// each HTTP broadcast.
    /// </summary>
    public SocketOptionsParameters Parameters = new();

    /// <summary>
    /// Not used: dates are read with <see cref="DateTimeFormat"/>.
    /// </summary>
    public readonly DateTimeStyles DateTimeStyles = DateTimeStyles.AdjustToUniversal;

    /// <summary>
    /// The format dates in models are read and written with, the one PostgREST uses.
    /// </summary>
    public string DateTimeFormat { get; set; } = @"yyyy'-'MM'-'dd' 'HH':'mm':'ss.FFFFFFK";

    /// <summary>
    /// Optional Postgrest client. When set, every model returned by
    /// <see cref="Supabase.Realtime.PostgresChanges.PostgresChangesResponse.Model{TModel}"/> and
    /// <c>OldModel&lt;TModel&gt;</c> has this client's context (BaseUrl, RequestClientOptions, headers) attached to
    /// it via <c>Attach&lt;T&gt;()</c> - enabling <c>Update</c>/<c>Delete</c> to be called directly on a model
    /// received from Realtime.
    ///
    /// Left null, Realtime remains usable standalone: models still deserialize normally, just without client context.
    /// The Supabase umbrella client wires this automatically to its own Postgrest client.
    /// </summary>
    public IPostgrestClient? PostgrestClient { get; set; }

    /// <summary>
    /// Builds the WebSocket transport <see cref="RealtimeSocket"/> connects through. Left null, the default
    /// <see cref="System.Net.WebSockets.ClientWebSocket"/>-backed transport is used. Set this to swap in a
    /// platform-specific transport, such as a browser-native adapter for Unity IL2CPP/WebGL builds.
    /// </summary>
    [ImplementedCapability("realtime.configuration.custom_websocket_transport")]
    public IWebSocketFactory? WebSocketFactory { get; set; }

    /// <summary>
    /// An HttpClient to send broadcasts over HTTP through. When null, the client builds and owns its own. The
    /// WebSocket does not use it, see <see cref="WebSocketFactory"/>.
    /// </summary>
    public HttpClient? HttpClient { get; set; }

    /// <summary>
    /// Whether the SDK adds trace context (<c>traceparent</c>, <c>tracestate</c>, <c>baggage</c>) to each broadcast sent over
    /// HTTP: the current activity's, or a new unsampled <c>traceparent</c> when there is none. Defaults to
    /// <see cref="Supabase.Core.Http.TracePropagation.Enabled"/>. <see cref="Supabase.Core.Http.TracePropagation.ForwardOnly"/>
    /// forwards the current activity's but originates none, and <see cref="Supabase.Core.Http.TracePropagation.Disabled"/>
    /// stops the SDK from injecting it; the .NET runtime's own injection is controlled through
    /// <see cref="System.Diagnostics.DistributedContextPropagator.Current"/>. The WebSocket carries no trace context.
    /// </summary>
    public Supabase.Core.Http.TracePropagation TracePropagation { get; set; } = Supabase.Core.Http.TracePropagation.Enabled;

    /// <summary>
    /// The proxy HTTP broadcasts go through when <see cref="HttpClient"/> is null. Ignored when
    /// <see cref="HttpClient"/> is set. The WebSocket does not use it, see <see cref="WebSocketFactory"/>.
    /// </summary>
    public IWebProxy? Proxy { get; set; }

    /// <summary>
    /// Returns the current access token. Called on connect and on every heartbeat, so a refreshed token reaches
    /// the server without calling <c>SetAuth</c>. A null result keeps the current token. A failure on connect
    /// propagates out of <c>ConnectAsync</c>; a failure on a heartbeat is logged and keeps the current token.
    /// </summary>
    [ImplementedCapability("realtime.configuration.access_token_callback")]
    public Func<Task<string?>>? RetrieveAccessToken { get; set; }

    /// <summary>
    /// Receives the socket's lifecycle diagnostics (connected, disconnected, reconnecting, heartbeat timeout) and every
    /// channel's state changes at <c>Debug</c>. Left null, the client logs nothing. Never carries credentials, tokens,
    /// payloads or the endpoint's query string.
    /// </summary>
    [ImplementedCapability("realtime.configuration.custom_logger")]
    public Microsoft.Extensions.Logging.ILogger? Logger { get; set; }

    /// <summary>
    /// The clock the socket heartbeat and probe, push timeouts, channel rejoin, reconnect delays, the
    /// <see cref="DisconnectOnEmptyChannelsAfter"/> delay and the HTTP broadcast timeout wait on. Defaults to
    /// <see cref="System.TimeProvider.System"/>; supply another provider to run them from a host's own timers, such as
    /// a frame loop where OS timers never fire. The WebSocket transport's own timers belong to the
    /// <see cref="IWebSocketFactory"/> and are not affected.
    /// </summary>
    public TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    internal bool IsProtocolVersionV2() => this.ProtocolVersion == ProtocolVersion.V2;
}
