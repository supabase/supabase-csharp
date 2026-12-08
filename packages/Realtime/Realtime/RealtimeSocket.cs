using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.ClientIdentification;
using Supabase.Core.Extensions;
using Supabase.Core.Logging;
using Supabase.Realtime.Broadcast;
using Supabase.Realtime.Exceptions;
using Supabase.Realtime.HttpSend;
using Supabase.Realtime.Interfaces;
using Supabase.Realtime.Socket;
using Supabase.Realtime.Sockets;
using Websocket.Client;
using static Supabase.Realtime.Constants;

namespace Supabase.Realtime;
/// <summary>
/// Socket connection handler.
/// </summary>
public class RealtimeSocket : IDisposable, IRealtimeSocket
{
    /// <summary>
    /// Returns whether or not the connection is alive.
    /// </summary>
    public bool IsConnected => this.connection.IsRunning;

    /// <summary>
    /// Returns whether or not the socket has opened and not closed since.
    /// </summary>
    internal bool IsOpen => this.isOpen;

    /// <summary>
    /// The Socket Endpoint
    /// </summary>
    private string EndpointUrl
    {
        get
        {
            var parameters = new Dictionary<string, string?>
            {
                { "token", this.options.Parameters.Token },
                { "apikey", this.options.Parameters.ApiKey },
                { "vsn", Core.Helpers.GetMappedToAttr(this.options.ProtocolVersion).Mapping }
            };

            return string.Format($"{this.endpoint}?{Utils.QueryString(parameters)}");
        }
    }

    /// <inheritdoc />
    public Func<Dictionary<string, string>>? GetHeaders { get; set; }

    /// <summary>
    /// Shortcut property that merges <see cref="GetHeaders"/> with <see cref="options"/>
    /// Headers specified in <see cref="options"/> take precedence over <see cref="GetHeaders"/>.
    /// The SDK's <c>X-Client-Info</c> is added unless one of them supplies it.
    /// </summary>
    internal Dictionary<string, string> Headers => WithClientInfo(this.GetHeaders != null
        ? this.GetHeaders().MergeLeft(this.options.Headers)
        : new Dictionary<string, string>(this.options.Headers));

    private static Dictionary<string, string> WithClientInfo(Dictionary<string, string> headers)
    {
        if (!headers.Keys.Any(IsClientInfo))
            headers[ClientInfoHeader.Name] = ClientInfoHeader.Of(typeof(Client));
        return headers;
    }

    private static bool IsClientInfo(string headerName) =>
        string.Equals(headerName, ClientInfoHeader.Name, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Reports each heartbeat to the owning client.
    /// </summary>
    internal Action<HeartbeatStatus, TimeSpan?>? OnHeartbeat;

    private readonly HandlerCollection<IRealtimeSocket.StateEventHandler> socketEventHandlers = new();
    private readonly HandlerCollection<IRealtimeSocket.MessageEventHandler> messageEventHandlers = new();
    private readonly HandlerCollection<IRealtimeSocket.HeartbeatEventHandler> heartbeatEventHandlers = new();
    private readonly HandlerCollection<IRealtimeSocket.ErrorEventHandler> errorEventHandlers = new();

    private readonly string endpoint;
    private const long NotWaiting = long.MaxValue;
    private static readonly TimeSpan NetworkWakeSpacing = TimeSpan.FromSeconds(2);

    private readonly ClientOptions options;
    private readonly IWebsocketClient connection;
    private readonly HttpBroadcaster httpBroadcaster;

    private ITimer? heartbeatTimer;
    private ITimer? probeTimer;
    private string? probeDeadlineRef;

    private bool hasSuccessfullyConnectedOnce;
    private bool hasPendingHeartbeat;
    private string? pendingHeartbeatRef;
    private string? probedHeartbeatRef;
    private readonly object heartbeatLock = new();
    private readonly Stopwatch heartbeatStopwatch = new();

    private readonly List<Action> buffer = new();
    private readonly object bufferLock = new();
    private bool isReconnecting;
    private bool isOpen;
    private bool disconnectRequested;
    private int reconnectionAttempts = 0;
    private readonly ITimer reconnectTimer;
    private readonly object reconnectLock = new();
    private long? attemptStartedAt;
    private long reconnectDueAt = NotWaiting;
    private Action stopWatchingNetworkPath = () => { };

    /// <summary>
    /// Initializes this Socket instance.
    /// </summary>
    /// <param name="endpoint"></param>
    /// <param name="options"></param>
    public RealtimeSocket(string endpoint, ClientOptions options)
    {
        this.endpoint = $"{endpoint}/{TransportWebsocket}";
        this.options = options;

        this.connection = (options.WebSocketFactory ?? DefaultWebSocketFactory.Instance)
            .Create(new Uri(this.EndpointUrl), () => this.Headers);
        this.httpBroadcaster = new HttpBroadcaster(endpoint, options, () => this.Headers);
        this.reconnectTimer = options.TimeProvider.CreateTimer(_ => this.Reconnect(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    Task IRealtimeSocket.HttpSendAsync(RealtimeChannel channel, string eventName, object payload, BroadcastPersistence? persistence, CancellationToken cancellationToken) =>
        this.httpBroadcaster.SendAsync(channel, eventName, payload, persistence, cancellationToken);

    void IDisposable.Dispose()
    {
        this.disconnectRequested = true;
        this.stopWatchingNetworkPath();
        this.StopHeartbeat();
        this.DisposeConnection();
    }

    /// <summary>
    /// Connects to a socket server and registers event listeners.
    /// </summary>
    public async Task Connect()
    {
        if (this.connection.IsRunning) return;

        this.disconnectRequested = false;

        var heartbeat = this.options.HeartbeatInterval;
        this.connection.ReconnectTimeout = heartbeat > TimeSpan.Zero ? heartbeat * 1.5 : null;
        this.connection.ErrorReconnectTimeout = null;

        this.connection.ReconnectionHappened.Subscribe(this.HandleSocketReconnectionHappened);
        this.connection.DisconnectionHappened.Subscribe(this.HandleSocketDisconnectionHappened);
        this.connection.MessageReceived.Subscribe(this.HandleSocketMessage);

        await this.connection.StartOrFail().ConfigureAwait(false);

        if (this.options.MonitorsNetworkPath)
            Debugger.Instance.Guard(this, () => this.stopWatchingNetworkPath = this.WatchNetworkPath(this.WakeReconnect));

        if (this.disconnectRequested)
        {
            this.stopWatchingNetworkPath();
            throw new RealtimeException("Disconnected before the socket opened.") { Reason = FailureHint.Reason.SocketError };
        }
    }

    /// <summary>
    /// Disconnects from the socket server.
    /// </summary>
    /// <param name="code"></param>
    /// <param name="reason"></param>
    public void Disconnect(WebSocketCloseStatus code = WebSocketCloseStatus.NormalClosure, string reason = "")
    {
        this.disconnectRequested = true;
        this.stopWatchingNetworkPath();
        this.StopHeartbeat();
        this.connection.IsReconnectionEnabled = false;
        this.connection.Stop(code, reason);
    }

    #region Event Listeners

    /// <summary>
    /// Adds a listener to be notified when the socket state changes.
    /// </summary>
    /// <param name="handler"></param>
    public void AddStateChangedHandler(IRealtimeSocket.StateEventHandler handler) => this.socketEventHandlers.Add(handler);

    /// <summary>
    /// Removes a specified listener from socket state changes.
    /// </summary>
    /// <param name="handler"></param>
    public void RemoveStateChangedHandler(IRealtimeSocket.StateEventHandler handler) => this.socketEventHandlers.Remove(handler);

    /// <summary>
    /// Notifies all listeners that the socket state has changed.
    /// </summary>
    /// <param name="newState"></param>
    private void NotifySocketStateChange(SocketState newState)
    {
        var snapshot = this.socketEventHandlers.Snapshot();

        if (snapshot.Length == 0) return;

        Debugger.Instance.Log(this, $"Socket State Change: {newState}");

        foreach (var handler in snapshot)
            Debugger.Instance.Guard(this, () => handler.Invoke(this, newState));
    }

    /// <summary>
    /// Clears all of the listeners from receiving event state changes.
    /// </summary>
    public void ClearStateChangedHandlers() =>
        this.socketEventHandlers.Clear();

    /// <summary>
    /// Adds a listener to be notified when a message is received.
    /// </summary>
    /// <param name="handler"></param>
    public void AddMessageReceivedHandler(IRealtimeSocket.MessageEventHandler handler) => this.messageEventHandlers.Add(handler);

    /// <summary>
    /// Removes a specified listener from messages received.
    /// </summary>
    /// <param name="handler"></param>
    public void RemoveMessageReceivedHandler(IRealtimeSocket.MessageEventHandler handler) => this.messageEventHandlers.Remove(handler);

    /// <summary>
    /// Notifies all listeners that the socket has received a message
    /// </summary>
    /// <param name="heartbeat"></param>
    private void NotifyMessageReceived(SocketResponse heartbeat)
    {
        foreach (var handler in this.messageEventHandlers.Snapshot())
            Debugger.Instance.Guard(this, () => handler.Invoke(this, heartbeat));
    }

    /// <summary>
    /// Clears all of the listeners from receiving event state changes.
    /// </summary>
    public void ClearMessageReceivedHandlers() =>
        this.messageEventHandlers.Clear();

    /// <summary>
    /// Adds a listener to be notified when a message is received.
    /// </summary>
    /// <param name="handler"></param>
    public void AddHeartbeatHandler(IRealtimeSocket.HeartbeatEventHandler handler) => this.heartbeatEventHandlers.Add(handler);

    /// <summary>
    /// Removes a specified listener from messages received.
    /// </summary>
    /// <param name="handler"></param>
    public void RemoveHeartbeatHandler(IRealtimeSocket.HeartbeatEventHandler handler) => this.heartbeatEventHandlers.Remove(handler);

    /// <summary>
    /// Notifies all listeners that the socket has received a heartbeat
    /// </summary>
    /// <param name="heartbeat"></param>
    private void NotifyHeartbeatReceived(SocketResponse heartbeat)
    {
        foreach (var handler in this.heartbeatEventHandlers.Snapshot())
            Debugger.Instance.Guard(this, () => handler.Invoke(this, heartbeat));
    }

    /// <summary>
    /// Clears all of the listeners from receiving event state changes.
    /// </summary>
    public void ClearHeartbeatHandlers() =>
        this.heartbeatEventHandlers.Clear();

    /// <summary>
    /// Adds an error event handler.
    /// </summary>
    /// <param name="handler"></param>
    public void AddErrorHandler(IRealtimeSocket.ErrorEventHandler handler) => this.errorEventHandlers.Add(handler);

    /// <summary>
    /// Removes an error event handler
    /// </summary>
    /// <param name="handler"></param>
    /// <exception cref="NotImplementedException"></exception>
    public void RemoveErrorHandler(IRealtimeSocket.ErrorEventHandler handler) => this.errorEventHandlers.Remove(handler);

    /// <summary>
    /// Clears Error Event Handlers
    /// </summary>
    public void ClearErrorHandlers() =>
        this.errorEventHandlers.Clear();

    private void NotifyErrorOccurred(RealtimeException exception)
    {
        this.NotifySocketStateChange(SocketState.Error);

        foreach (var handler in this.errorEventHandlers.Snapshot())
            Debugger.Instance.Guard(this, () => handler.Invoke(this, exception));
    }

    #endregion

    /// <summary>
    /// Pushes formatted data to the socket server.
    ///
    /// If the connection is not alive, the data will be placed into a buffer to be sent when reconnected.
    /// </summary>
    /// <param name="data"></param>
    public void Push(SocketRequest data)
    {
        Debugger.Instance.Log(this,
            $"Socket Push [topic: {data.Topic}, event: {data.Event}, ref: {data.Ref}]:\n\t{JsonSerializer.Serialize(data.Payload, new JsonSerializerOptions { WriteIndented = true })}");

        void SendInlineToKeepPushesOrdered() => this.EncodeAndSend(data);

        if (this.connection.IsRunning)
            SendInlineToKeepPushesOrdered();
        else
            this.Buffer(SendInlineToKeepPushesOrdered);
    }

    private void Buffer(Action send)
    {
        lock (this.bufferLock)
            this.buffer.Add(send);
    }

    private List<Action> TakeBuffered()
    {
        lock (this.bufferLock)
        {
            var pending = new List<Action>(this.buffer);
            this.buffer.Clear();
            return pending;
        }
    }

    private void EncodeAndSend(SocketRequest data)
    {
        try
        {
            this.Write(data);
        }
        catch (Exception e)
        {
            Debugger.Instance.Log(this, $"Socket Push failed [topic: {data.Topic}, event: {data.Event}]", e);
        }
    }

    private void Write(SocketRequest data)
    {
        if (data.Payload is BinaryBroadcast broadcast)
            this.connection.Send(WireFrame.UserBroadcastPush(data.JoinRef!, data.Ref!, data.Topic!, broadcast));
        else
            this.options.Encode!(data, encoded => this.connection.Send(this.options.ProtocolVersion == ProtocolVersion.V2 ? WireFrame.ToTextFrame(encoded) : encoded));
    }

    /// <summary>
    /// Returns the latency (in millis) of roundtrip time from socket to server and back.
    /// </summary>
    /// <returns></returns>
    public Task<double> GetLatency()
    {
        var tsc = new TaskCompletionSource<double>();
        var start = DateTime.Now;
        var pingRef = Guid.NewGuid().ToString();

        // ReSharper disable once ConvertToLocalFunction
        IRealtimeSocket.MessageEventHandler? messageHandler = null;
        messageHandler = (_, messageResponse) =>
        {
            if (messageResponse.Ref != pingRef) return;

            this.RemoveMessageReceivedHandler(messageHandler!);
            tsc.SetResult((DateTime.Now - start).TotalMilliseconds);
        };
        this.AddMessageReceivedHandler(messageHandler);

        this.Push(new SocketRequest { Topic = "phoenix", Event = "heartbeat", Ref = pingRef });

        return tsc.Task;
    }

    /// <summary>
    /// Maintains a heartbeat connection with the socket server to prevent disconnection.
    /// </summary>
    private void SendHeartbeat()
    {
        if (!this.connection.IsRunning) return;

        if (this.hasPendingHeartbeat)
        {
            if (this.pendingHeartbeatRef == this.probedHeartbeatRef) return;

            this.hasPendingHeartbeat = false;
            Debugger.Instance.Log(this, "Socket Heartbeat Timeout: Attempting to re-establish a connection.");
            this.options.Logger.BackgroundWorkEvent(RealtimeLogging.Category, "heartbeat timed out, reconnecting");
            this.OnHeartbeat?.Invoke(HeartbeatStatus.Timeout, null);
            _ = this.connection.Reconnect();
            return;
        }

        this.hasPendingHeartbeat = true;
        this.pendingHeartbeatRef = this.MakeMsgRef();
        this.heartbeatStopwatch.Restart();
        this.OnHeartbeat?.Invoke(HeartbeatStatus.Sent, null);

        this.Push(new SocketRequest
        {
            Topic = "phoenix", Event = "heartbeat", Ref = this.pendingHeartbeatRef,
            Payload = new Dictionary<string, string>()
        });
    }

    /// <summary>
    /// Called when the socket opens, registers the heartbeat thread and cancels the reconnection timer.
    /// </summary>
    private void HandleSocketOpened()
    {
        this.reconnectTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        this.reconnectionAttempts = 0;
        this.hasSuccessfullyConnectedOnce = true;

        // Was a reconnection attempt
        if (this.isReconnecting)
            this.NotifySocketStateChange(SocketState.Reconnect);

        // Reset flag for reconnections
        this.isReconnecting = false;

        Debugger.Instance.Log(this, $"Socket Connected to: {this.EndpointUrl}");
        this.options.Logger.BackgroundWorkEvent(RealtimeLogging.Category, "connected");

        this.StartHeartbeat();

        // Send any pending `Push` messages that were queued while socket was disconnected.
        this.FlushBuffer();

        this.isOpen = true;
        this.NotifySocketStateChange(SocketState.Open);
    }

    private void StartHeartbeat()
    {
        lock (this.heartbeatLock)
        {
            var timerStartedOnceStored = this.options.TimeProvider.CreateTimer(_ => Debugger.Instance.Guard(this, this.EmitHeartbeat), null,
                Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            this.heartbeatTimer?.Dispose();
            this.heartbeatTimer = timerStartedOnceStored;
            this.hasPendingHeartbeat = false;
            timerStartedOnceStored.Change(TimeSpan.Zero, this.options.HeartbeatInterval);
        }
    }

    private void StopHeartbeat()
    {
        lock (this.heartbeatLock)
        {
            this.heartbeatTimer?.Dispose();
            this.heartbeatTimer = null;
            this.probeTimer?.Dispose();
            this.probeTimer = null;
            this.probeDeadlineRef = null;
        }
    }

    private void EmitHeartbeat()
    {
        lock (this.heartbeatLock)
            this.SendHeartbeat();
    }

    /// <summary>
    /// Sends a heartbeat now (unless one is already awaiting its reply) and, if that heartbeat is still unanswered
    /// after <see cref="ClientOptions.ProbeTimeout"/>, sends the next one, which reconnects. The deadline runs on
    /// <see cref="ClientOptions.TimeProvider"/> rather than a thread-pool task, so single-threaded hosts (Unity WebGL)
    /// can probe too.
    /// </summary>
    internal void Probe() => Debugger.Instance.Guard(this, () =>
    {
        lock (this.heartbeatLock)
        {
            if (!this.isOpen) return;

            if (!this.hasPendingHeartbeat)
                this.SendHeartbeat();

            var probed = this.pendingHeartbeatRef;
            this.probedHeartbeatRef = probed;

            if (this.probeTimer != null && this.probeDeadlineRef == probed) return;

            this.probeTimer?.Dispose();
            var deadline = this.options.TimeProvider.CreateTimer(_ => this.ProbeDeadlinePassed(probed), null,
                Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            this.probeTimer = deadline;
            this.probeDeadlineRef = probed;
            deadline.Change(this.options.ProbeTimeout, Timeout.InfiniteTimeSpan);
        }
    });

    private void ProbeDeadlinePassed(string? probed) => Debugger.Instance.Guard(this, () =>
    {
        lock (this.heartbeatLock)
        {
            if (this.probeDeadlineRef != probed) return;

            this.probeTimer?.Dispose();
            this.probeTimer = null;
            this.probeDeadlineRef = null;

            if (!this.hasPendingHeartbeat || this.pendingHeartbeatRef != probed) return;

            this.probedHeartbeatRef = null;
            this.SendHeartbeat();
        }
    });

    #region Socket Event Handlers

    /// <summary>
    /// The socket has reconnected (or connected)
    /// </summary>
    /// <param name="reconnectionInfo"></param>
    private void HandleSocketReconnectionHappened(ReconnectionInfo reconnectionInfo)
    {
        Debugger.Instance.Log(this, $"Socket Reconnection: {reconnectionInfo.Type}");
        this.options.Logger.BackgroundWorkEvent(RealtimeLogging.Category, $"reconnection {reconnectionInfo.Type}");

        if (this.disconnectRequested)
        {
            this.Disconnect();
            return;
        }

        if (reconnectionInfo.Type != ReconnectionType.Initial)
            this.isReconnecting = true;

        this.HandleSocketOpened();
    }

    /// <summary>
    /// The socket has disconnected, called either through a socket closing or erroring.
    /// </summary>
    /// <param name="disconnectionInfo"></param>
    private void HandleSocketDisconnectionHappened(DisconnectionInfo disconnectionInfo)
    {
        Debugger.Instance.Log(this, $"Socket Disconnection: {disconnectionInfo.Type}", disconnectionInfo.Exception);
        this.options.Logger.BackgroundWorkEvent(RealtimeLogging.Category, $"disconnected ({disconnectionInfo.Type})");

        if (disconnectionInfo.Type != DisconnectionType.Error)
            this.MarkAttemptStarted();

        if (this.isOpen)
        {
            this.isOpen = false;
            this.NotifySocketStateChange(SocketState.Close);
        }

        if (disconnectionInfo.Exception != null)
            this.HandleSocketError(disconnectionInfo);
        else
            this.HandleSocketClosed(disconnectionInfo);
    }

    /// <summary>
    /// Parses a received socket message into a non-generic type.
    /// </summary>
    /// <param name="args"></param>
    private void HandleSocketMessage(ResponseMessage args) => Debugger.Instance.Guard(this, () =>
    {
        byte[]? binaryPayload = null;
        var message = args.MessageType == WebSocketMessageType.Binary
            ? WireFrame.ToMessage(args.Binary!, out binaryPayload)
            : this.options.ProtocolVersion == ProtocolVersion.V2 ? WireFrame.ToMessage(args.Text!) : args.Text!;
        this.options.Decode!(message, decoded =>
        {
            Debugger.Instance.Log(this, $"Socket Message Received:\n\t{args.Text}");

            // Send Separate heartbeat event
            if (decoded!.Ref != null && decoded.Ref == this.pendingHeartbeatRef)
            {
                this.hasPendingHeartbeat = false;
                var status = decoded.Payload?.Status == PhoenixStatusOk ? HeartbeatStatus.Ok : HeartbeatStatus.Error;
                this.OnHeartbeat?.Invoke(status, this.heartbeatStopwatch.Elapsed);
                this.NotifyHeartbeatReceived(decoded);
                return;
            }

            decoded.Json = message;
            decoded.BinaryPayload = binaryPayload;
            this.NotifyMessageReceived(decoded);
        });
    });

    /// <summary>
    /// Handles socket errors, increments reconnection count if a connection has been established at least once.
    /// </summary>
    /// <param name="disconnectionInfo"></param>
    /// <exception cref="Exception"></exception>
    private void HandleSocketError(DisconnectionInfo? disconnectionInfo = null)
    {
        switch (this.hasSuccessfullyConnectedOnce)
        {
            case true:
                {
                    this.isReconnecting = true;
                    if (disconnectionInfo is not { Type: DisconnectionType.Error })
                        break;

                    var delay = new TimeSpan(Math.Max(0, this.options.ReconnectAfterInterval(++this.reconnectionAttempts).Ticks));
                    lock (this.reconnectLock)
                    {
                        this.reconnectDueAt = this.SinceAttemptStarted.Ticks + delay.Ticks;
                        this.reconnectTimer.Change(delay, Timeout.InfiniteTimeSpan);
                    }

                    var nextInterval = DateTime.Now.Add(delay);
                    Debugger.Instance.Log(this, $"Next reconnection attempt will occur at: {nextInterval}");
                    this.options.Logger.BackgroundWorkEvent(RealtimeLogging.Category, "reconnection attempt scheduled");
                    break;
                }
            case false when disconnectionInfo is { Exception: not RealtimeException }:
                this.NotifyErrorOccurred(RealtimeException.FromDisconnectionInfo(disconnectionInfo));
                break;
        }
    }

    private void Reconnect()
    {
        this.MarkAttemptStarted();
        if (!this.disconnectRequested && !this.connection.IsRunning)
            _ = this.connection.Reconnect();
    }

    private TimeSpan SinceAttemptStarted =>
        this.attemptStartedAt is { } startedAt ? this.options.TimeProvider.GetElapsedTime(startedAt) : TimeSpan.Zero;

    private void MarkAttemptStarted()
    {
        lock (this.reconnectLock)
        {
            this.reconnectDueAt = NotWaiting;
            this.reconnectTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            this.attemptStartedAt = this.options.TimeProvider.GetTimestamp();
        }
    }

    private void WakeReconnect()
    {
        lock (this.reconnectLock)
        {
            if (this.reconnectDueAt != NotWaiting)
            {
                var wakeAt = Math.Min(this.reconnectDueAt, NetworkWakeSpacing.Ticks);
                this.reconnectTimer.Change(new TimeSpan(Math.Max(0, wakeAt - this.SinceAttemptStarted.Ticks)), Timeout.InfiniteTimeSpan);
            }
        }
    }

    /// <summary>
    /// Watches the platform's network monitor: runs <paramref name="networkIsBack"/> each time the platform reports a
    /// network change that leaves the device with a network, until the returned action is called.
    /// </summary>
    [ExcludeFromCodeCoverage]
    internal virtual Action WatchNetworkPath(Action networkIsBack)
    {
        void Report(object? sender, EventArgs change) => Debugger.Instance.Guard(this, () =>
        {
            if (NetworkInterface.GetIsNetworkAvailable())
                networkIsBack();
        });

        NetworkChange.NetworkAddressChanged += Report;
        return () => NetworkChange.NetworkAddressChanged -= Report;
    }

    /// <summary>
    /// Begins the reconnection thread with a progressively increasing interval.
    /// </summary>
    private void HandleSocketClosed(DisconnectionInfo? disconnectionInfo = null) => Debugger.Instance.Log(this, $"Socket Closed at {DateTime.Now.ToLocalTime()}", disconnectionInfo?.Exception);

    #endregion

    /// <summary>
    /// Generates an incrementing identifier for message references - this reference is used
    /// to coordinate requests with their responses.
    /// </summary>
    /// <returns></returns>
    public string MakeMsgRef() => Guid.NewGuid().ToString();

    /// <summary>
    /// Returns the expected reply event name based off a generated message ref.
    /// </summary>
    /// <param name="msgRef"></param>
    /// <returns></returns>
    public string ReplyEventName(string msgRef) => $"chan_reply_{msgRef}";

    /// <summary>
    /// Dispose of the web socket connection.
    /// </summary>
    private async void DisposeConnection()
    {
        await this.connection.Stop(WebSocketCloseStatus.NormalClosure, string.Empty).ConfigureAwait(false);
        this.connection.Dispose();
    }

    /// <summary>
    /// Flushes `Push` requests added while a socket was disconnected.
    /// </summary>
    private void FlushBuffer()
    {
        if (!this.connection.IsRunning) return;

        var pending = this.TakeBuffered();
        if (pending.Count == 0) return;

        Debugger.Instance.Log(this,
            $"Socket Flushing Buffer: Connection has been reestablished and socket is sending {pending.Count} messages");
        foreach (var send in pending)
        {
            send();
        }
    }
}
