using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Attributes;
using Supabase.Core.Logging;
using Supabase.Realtime.Broadcast;
using Supabase.Realtime.Channel;
using Supabase.Realtime.Exceptions;
using Supabase.Realtime.Interfaces;
using Supabase.Realtime.Models;
using Supabase.Realtime.PostgresChanges;
using Supabase.Realtime.Presence;
using Supabase.Realtime.Socket;
using Supabase.Realtime.Socket.Responses;
using static Supabase.Realtime.Constants;
using static Supabase.Realtime.Interfaces.IRealtimeChannel;
using static Supabase.Realtime.PostgresChanges.PostgresChangesOptions;

// ReSharper disable InvalidXmlDocComment

[assembly: InternalsVisibleTo("Realtime.Tests")]

namespace Supabase.Realtime;

/// <summary>
/// A channel on a Realtime server, created by <see cref="Client.Channel(string)"/>.
/// </summary>
public class RealtimeChannel : IRealtimeChannel
{
    /// <inheritdoc />
    public bool IsClosed => this.State == ChannelState.Closed;

    /// <inheritdoc />
    public bool IsErrored => this.State == ChannelState.Errored;

    /// <inheritdoc />
    public bool IsJoined => this.State == ChannelState.Joined;

    /// <inheritdoc />
    public bool IsJoining => this.State == ChannelState.Joining;

    /// <inheritdoc />
    public bool IsLeaving => this.State == ChannelState.Leaving;

    /// <inheritdoc />
    public string Topic { get; }

    /// <inheritdoc />
    public ChannelState State { get; private set; } = ChannelState.Closed;

    /// <inheritdoc />
    public ChannelOptions Options { get; }

    /// <inheritdoc />
    public BroadcastOptions? BroadcastOptions { get; private set; } = new();

    /// <inheritdoc />
    public PresenceOptions? PresenceOptions { get; private set; }

    /// <inheritdoc />
    public List<PostgresChangesOptions> PostgresChangesOptions { get; } = new();

    /// <inheritdoc />
    public bool HasJoinedOnce { get; private set; }

    /// <summary>
    /// Whether the channel is subscribed: set once a join succeeds, cleared by <see cref="Unsubscribe"/> or when the server closes the channel.
    /// </summary>
    public bool IsSubscribed;

    /// <inheritdoc />
    [ImplementedCapability("realtime.subscriptions.broadcast", "Typed broadcast payloads via generics; better-typed than JS on('broadcast', ...).")]
    public IRealtimeBroadcast? Broadcast() => this.broadcast;

    /// <summary>
    /// Returns the broadcast helper registered with <c>Register</c>, typed by its model.
    /// </summary>
    /// <typeparam name="TBroadcastModel">The model the helper was registered with.</typeparam>
    /// <returns>The broadcast helper, or null when broadcast was not registered.</returns>
    /// <exception cref="InvalidCastException">Broadcast was registered with another model.</exception>
    public RealtimeBroadcast<TBroadcastModel>? Broadcast<TBroadcastModel>() where TBroadcastModel : BaseBroadcast =>
        this.broadcast != null ? (RealtimeBroadcast<TBroadcastModel>) this.broadcast : default;

    /// <inheritdoc />
    public IRealtimePresence? Presence() => this.presence;

    /// <summary>
    /// Returns the presence helper registered with <c>Register</c>, typed by its model.
    /// </summary>
    /// <typeparam name="TPresenceModel">The model the helper was registered with.</typeparam>
    /// <returns>The presence helper, or null when presence was not registered.</returns>
    /// <exception cref="InvalidCastException">Presence was registered with another model.</exception>
    public RealtimePresence<TPresenceModel>? Presence<TPresenceModel>() where TPresenceModel : BasePresence =>
        this.presence != null ? (RealtimePresence<TPresenceModel>) this.presence : default;

    /// <summary>
    /// The initial request to join a channel (repeated on channel disconnect)
    /// </summary>
    internal Push? JoinPush;

    internal Push? LastPush;

    // Event handlers that pass events to typed instances for broadcast and presence.
    internal delegate void BroadcastEventHandler(IRealtimeChannel sender, SocketResponse response);

    internal delegate void PresenceDiffHandler(IRealtimeChannel sender, SocketResponse response);

    internal delegate void PresenceSyncHandler(IRealtimeChannel sender, SocketResponse response);

    internal BroadcastEventHandler? BroadcastHandler;
    internal PresenceDiffHandler? PresenceDiff;
    internal PresenceSyncHandler? PresenceSync;
    private Func<PresenceOptions>? presenceJoinOptions;
    private Action? endPresence;

    /// <summary>
    /// Buffer of Pushes held because of Socket availability
    /// </summary>
    private readonly List<Push> buffer = new();

    internal IRealtimeSocket Socket { get; private set; }
    internal Func<IRealtimeSocket?>? ClientSocket;
    internal Func<Task?>? ConnectClient;
    private IRealtimePresence? presence;
    private IRealtimeBroadcast? broadcast;
    private RealtimeException? exception;

    private readonly HandlerCollection<StateChangedHandler> stateChangedHandlers = new();
    private readonly HandlerCollection<MessageReceivedHandler> messageReceivedHandlers = new();
    private readonly HandlerCollection<ErrorEventHandler> errorEventHandlers = new();
    private readonly HandlerCollection<SystemMessageHandler> systemMessageHandlers = new();

    private bool CanPush => this.IsJoined && this.Socket.IsConnected;
    private bool hasJoinedOnce;
    private int subscribeCancellations;
    private readonly ITimer rejoinTimer;
    private readonly TimeSpan rejoinInterval;
    private readonly object rejoinTimerGate = new();
    private bool isRejoinTimerRunning;
    private bool isRejoining;
    private PostgresChangesWait? postgresChangesWait;

    private List<Binding> bindings = [];

    /// <summary>
    /// Initializes a channel on <paramref name="socket"/>. Prefer <see cref="Client.Channel(string)"/>, which also
    /// tracks the channel and connects the client on <see cref="Subscribe"/>. Call <see cref="Subscribe"/> to receive events.
    /// </summary>
    /// <param name="socket">The socket the channel sends and receives through.</param>
    /// <param name="channelName">The channel's topic, used as it is.</param>
    /// <param name="options">The channel options.</param>
    public RealtimeChannel(IRealtimeSocket socket, string channelName, ChannelOptions options)
    {
        this.Topic = channelName;
        this.Options = options;
        this.Options.Parameters ??= new Dictionary<string, string>();

        this.Socket = socket;
        this.Socket.AddStateChangedHandler(this.HandleSocketStateChanged);

        this.rejoinInterval = options.ClientOptions.Timeout;
        this.rejoinTimer = options.ClientOptions.TimeProvider.CreateTimer(_ => Debugger.Instance.Guard(this, this.HandleRejoinTimerElapsed), null,
            Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>
    /// Handles socket state changes, specifically when a socket reconnects this channel (if previously subscribed)
    /// should also rejoin.
    /// </summary>
    /// <param name="_"></param>
    /// <param name="state"></param>
    private void HandleSocketStateChanged(IRealtimeSocket _, SocketState state)
    {
        if (state != SocketState.Reconnect || !this.IsSubscribed) return;

        this.Rejoin();
    }

    /// <inheritdoc />
    [ImplementedCapability("realtime.presence.presence_key", "Set via Channel.Register<TPresence>(presenceKey).")]
    [ImplementedCapability("realtime.subscriptions.broadcast", "Typed broadcast payloads via generics; better-typed than JS on('broadcast', ...).")]
    [ImplementedCapability("realtime.subscriptions.postgres_changes", "Model-typed path via SupabaseTable.On (blessed) plus the low-level Channel().Register(PostgresChangesOptions).")]
    public RealtimeBroadcast<TBroadcastResponse> Register<TBroadcastResponse>(bool broadcastSelf = false,
        bool broadcastAck = false) where TBroadcastResponse : BaseBroadcast =>
        this.Register<TBroadcastResponse>(new BroadcastOptions(broadcastSelf, broadcastAck));

    /// <inheritdoc />
    public RealtimeBroadcast<TBroadcastResponse> Register<TBroadcastResponse>(BroadcastOptions options) where TBroadcastResponse : BaseBroadcast
    {
        if (this.broadcast != null)
            throw new InvalidOperationException(
                "Register can only be called with broadcast options for a channel once.");

        if (!this.Options.IsPrivate && options.Replay != null)
            throw new InvalidOperationException(
                $"Broadcast replay requires a private channel, but '{this.Topic}' is public.");

        this.BroadcastOptions = options;

        var instance =
            new RealtimeBroadcast<TBroadcastResponse>(this, this.BroadcastOptions, this.Options.SerializerSettings);
        this.broadcast = instance;

        this.BroadcastHandler = (_, response) => this.broadcast.TriggerReceived(response);

        return instance;
    }

    /// <inheritdoc />
    public RealtimePresence<TPresenceResponse> Register<TPresenceResponse>(string presenceKey)
        where TPresenceResponse : BasePresence =>
        this.Register<TPresenceResponse>(PresenceOptions.WithPresence(presenceKey));

    /// <inheritdoc />
    public RealtimePresence<TPresenceResponse> Register<TPresenceResponse>(PresenceOptions options)
        where TPresenceResponse : BasePresence
    {
        if (this.presence != null)
            throw new InvalidOperationException(
                "Register can only be called with presence options for a channel once.");

        this.PresenceOptions = options;
        var instance = new RealtimePresence<TPresenceResponse>(this, options, this.Options.SerializerSettings);
        this.presence = instance;

        this.PresenceSync = (_, response) => this.presence.TriggerSync(response);
        this.PresenceDiff = (_, response) => this.presence.TriggerDiff(response);
        this.presenceJoinOptions = instance.JoinOptions;
        this.endPresence = instance.End;

        return instance;
    }

    /// <inheritdoc />
    public void AddStateChangedHandler(StateChangedHandler stateChangedHandler) => this.stateChangedHandlers.Add(stateChangedHandler);

    /// <inheritdoc />
    public void RemoveStateChangedHandler(StateChangedHandler stateChangedHandler) => this.stateChangedHandlers.Remove(stateChangedHandler);

    /// <inheritdoc />
    public void ClearStateChangedHandlers() =>
        this.stateChangedHandlers.Clear();

    /// <summary>
    /// Notifies registered listeners that a channel state has changed.
    /// </summary>
    /// <param name="state"></param>
    /// <param name="shouldRejoin"></param>
    private void NotifyStateChanged(ChannelState state, bool shouldRejoin = true)
    {
        this.State = state;
        this.Options.ClientOptions.Logger.BackgroundWorkEvent(RealtimeLogging.Category, $"channel {this.Topic} {state}");

        this.isRejoining = shouldRejoin;
        if (shouldRejoin)
            this.StartRejoinTimer();
        else
            this.StopRejoinTimer();

        foreach (var handler in this.stateChangedHandlers.Snapshot())
        {
            try
            {
                handler.Invoke(this, state);
            }
            catch (Exception ex)
            {
                Debugger.Instance.Log(this, ex.Message, ex);
            }
        }
    }

    /// <inheritdoc />
    public void AddMessageReceivedHandler(MessageReceivedHandler messageReceivedHandler) => this.messageReceivedHandlers.Add(messageReceivedHandler);

    /// <inheritdoc />
    public void RemoveMessageReceivedHandler(MessageReceivedHandler messageReceivedHandler) => this.messageReceivedHandlers.Remove(messageReceivedHandler);

    /// <inheritdoc />
    public void ClearMessageReceivedHandlers() =>
        this.messageReceivedHandlers.Clear();

    /// <summary>
    /// Notifies registered listeners that a channel message has been received.
    /// </summary>
    /// <param name="message"></param>
    private void NotifyMessageReceived(SocketResponse message)
    {
        foreach (var handler in this.messageReceivedHandlers.Snapshot())
            Debugger.Instance.Guard(this, () => handler.Invoke(this, message));
    }

    /// <inheritdoc />
    public IRealtimeChannel OnPostgresChange(PostgresChangesHandler postgresChangeHandler, ListenType listenType,
        PostgresChangesFilter? filter = null)
    {
        filter ??= new PostgresChangesFilter();
        var options = new PostgresChangesOptions(filter.Schema, filter.Table, listenType, filter.Filter);
        this.RegisterPostgresChangesOptions(options);

        // A second listener with the same options gets its own binding. The server answers one entry per listener.
        var binding = this.bindings.FirstOrDefault(b => b.Handler == null && options.Equals(b.Options));
        if (binding == null)
        {
            binding = new Binding { Options = options };
            this.bindings.Add(binding);
        }

        binding.Handler = postgresChangeHandler;
        binding.ListenType = listenType;
        return this;
    }

    /// <inheritdoc />
    [Obsolete("Favor OnPostgresChange instead.")]
    [ImplementedCapability("realtime.subscriptions.postgres_changes", "Model-typed path via SupabaseTable.On (blessed) plus the low-level Channel().Register(PostgresChangesOptions).")]
    public void AddPostgresChangeHandler(ListenType listenType, PostgresChangesHandler postgresChangeHandler) => this.BindPostgresChangesHandler(listenType, postgresChangeHandler);

    /// <inheritdoc />
    public void RemovePostgresChangeHandler(ListenType listenType, PostgresChangesHandler postgresChangeHandler) => this.RemovePostgresChangesFromBinding(listenType, postgresChangeHandler);

    /// <inheritdoc />
    public void ClearPostgresChangeHandlers() => this.bindings.Clear();

    /// <inheritdoc />
    public void AddErrorHandler(ErrorEventHandler handler) => this.errorEventHandlers.Add(handler);

    /// <inheritdoc />
    public void RemoveErrorHandler(ErrorEventHandler handler) => this.errorEventHandlers.Remove(handler);

    /// <inheritdoc />
    public void ClearErrorHandlers() =>
        this.errorEventHandlers.Clear();

    /// <inheritdoc />
    public void AddSystemMessageHandler(SystemMessageHandler handler) => this.systemMessageHandlers.Add(handler);

    /// <inheritdoc />
    public void RemoveSystemMessageHandler(SystemMessageHandler handler) => this.systemMessageHandlers.Remove(handler);

    /// <inheritdoc />
    public void ClearSystemMessageHandlers() => this.systemMessageHandlers.Clear();

    private void NotifySystemMessage(SystemMessage message)
    {
        foreach (var handler in this.systemMessageHandlers.Snapshot())
            Debugger.Instance.Guard(this, () => handler.Invoke(this, message));
    }

    private void NotifyErrorOccurred(RealtimeException exception)
    {
        this.exception = exception;

        this.NotifyStateChanged(ChannelState.Errored);

        foreach (var handler in this.errorEventHandlers.Snapshot())
            handler.Invoke(this, exception);
    }

    /// <summary>
    /// Notifies listeners of a postgres change message being received.
    /// </summary>
    /// <param name="eventType"></param>
    /// <param name="response"></param>
    private void NotifyPostgresChanges(EventType eventType, PostgresChangesResponse response)
    {
        var listenType = eventType switch
        {
            EventType.Insert => ListenType.Inserts,
            EventType.Delete => ListenType.Deletes,
            EventType.Update => ListenType.Updates,
            _ => ListenType.All
        };

        this.InvokeProperlyHandlerFromBind(listenType, response);
    }

    /// <inheritdoc />
    [Obsolete("Favor OnPostgresChange instead.")]
    public IRealtimeChannel Register(PostgresChangesOptions postgresChangesOptions)
    {
        this.RegisterPostgresChangesOptions(postgresChangesOptions);
        return this;
    }

    /// <summary>
    /// Records postgres_changes options for this channel and binds them, so both <see cref="Register"/>
    /// and <see cref="OnPostgresChange"/> share a single registration path.
    /// </summary>
    /// <param name="postgresChangesOptions"></param>
    internal void RegisterPostgresChangesOptions(PostgresChangesOptions postgresChangesOptions)
    {
        if (this.IsJoined || this.IsJoining)
            throw new RealtimeException(
                $"Cannot add `postgres_changes` callbacks for {this.Topic} after `Subscribe()`.")
            {
                Reason = FailureHint.Reason.StateInvalid,
            };

        this.PostgresChangesOptions.Add(postgresChangesOptions);
        this.BindPostgresChangesOptions(postgresChangesOptions);
    }

    /// <inheritdoc />
    [ImplementedCapability("realtime.subscriptions.postgres_changes_wait")]
    public void WaitForPostgresChanges() => this.postgresChangesWait = PostgresChangesWait.ForServerDefault;

    /// <inheritdoc />
    [ImplementedCapability("realtime.subscriptions.postgres_changes_wait")]
    public void WaitForPostgresChanges(TimeSpan timeout) => this.postgresChangesWait = PostgresChangesWait.For(timeout);

    /// <inheritdoc />
    [ImplementedCapability("realtime.channel.subscribe")]
    public Task<IRealtimeChannel> Subscribe(int timeoutMs = DefaultTimeout)
    {
        if (this.IsSubscribed && !this.IsErrored)
            return this.IsJoining ? this.WaitForJoin() : Task.FromResult(this as IRealtimeChannel);

        if (this.ConnectClient?.Invoke() is { } connecting)
            return this.SubscribeOnceConnected(connecting, timeoutMs).Unwrap();

        if (this.ClientSocket?.Invoke() is { } socket)
        {
            this.Socket = socket;
            this.Socket.AddStateChangedHandler(this.HandleSocketStateChanged);
        }

        this.PresenceOptions = this.presenceJoinOptions?.Invoke();
        this.JoinPush = this.GenerateJoinPush();
        var joining = this.WaitForJoin();

        // Set a flag to prevent multiple join attempts.
        this.hasJoinedOnce = true;

        // Init and send join.
        this.Rejoin(timeoutMs);

        return joining;
    }

    private Task<IRealtimeChannel> WaitForJoin()
    {
        var tsc = new TaskCompletionSource<IRealtimeChannel>();
        StateChangedHandler? channelCallback = null;

        channelCallback = (sender, state) =>
        {
            switch (state)
            {
                // Success!
                case ChannelState.Joined:
                    this.HasJoinedOnce = true;
                    this.IsSubscribed = true;

                    sender.RemoveStateChangedHandler(channelCallback!);

                    tsc.TrySetResult(this);
                    break;
                // Failure
                case ChannelState.Closed:
                case ChannelState.Errored:
                    sender.RemoveStateChangedHandler(channelCallback!);
                    tsc.TrySetException(state == ChannelState.Errored ? this.exception : ClosedBeforeItJoined());
                    break;
            }
        };

        this.AddStateChangedHandler(channelCallback);

        return tsc.Task;
    }

    private async Task<Task<IRealtimeChannel>> SubscribeOnceConnected(Task connecting, int timeoutMs)
    {
        var cancellations = this.subscribeCancellations;
        await connecting.ConfigureAwait(false);
        if (cancellations != this.subscribeCancellations)
            throw ClosedBeforeItJoined();

        return this.Subscribe(timeoutMs);
    }

    internal void CancelSubscribe() => this.subscribeCancellations++;

    private static RealtimeException ClosedBeforeItJoined() =>
        new("Channel closed before it joined") { Reason = FailureHint.Reason.ChannelJoinFailure };

    /// <inheritdoc />
    [ImplementedCapability("realtime.channel.unsubscribe")]
    public IRealtimeChannel Unsubscribe()
    {
        this.CancelSubscribe();
        this.IsSubscribed = false;

        this.NotifyStateChanged(ChannelState.Leaving);

        var leavePush = new Push(this.Socket, this, ChannelEventLeave);
        leavePush.Send();

        this.NotifyStateChanged(ChannelState.Closed, false);
        this.endPresence?.Invoke();

        return this;
    }

    /// <inheritdoc />
    [ImplementedCapability("realtime.channel.broadcast")]
    public Push Push(string eventName, string? type = null, object? payload = null, int timeoutMs = DefaultTimeout)
    {
        if (!this.hasJoinedOnce)
        {
            throw new RealtimeException(
                $"Tried to push '{eventName}' to '{this.Topic}' before joining. Use `Channel.Subscribe()` before pushing events")
            {
                Reason = FailureHint.Reason.ChannelNotOpen
            };
        }

        var push = new Push(this.Socket, this, eventName, type, payload, timeoutMs);
        this.Enqueue(push);

        return push;
    }

    /// <inheritdoc />
    [ImplementedCapability("realtime.channel.broadcast")]
    public Task<bool> Send(ChannelEventName eventName, string? type, object payload, int timeoutMs = DefaultTimeout) =>
        IsOk(this.SendForReply(eventName, type, payload, timeoutMs));

    /// <summary>
    /// Sends a push and returns the server's reply, or null when the server sends none.
    /// </summary>
    internal Task<SocketResponse?> SendForReply(ChannelEventName eventName, string? type, object payload, int timeoutMs, CancellationToken cancellationToken = default)
    {
        var push = this.Push(Core.Helpers.GetMappedToAttr(eventName).Mapping, type, payload, timeoutMs);
        return this.ServerReplies(eventName)
            ? PushAwaiter.ReplyAsync(push, cancellationToken)
            : Task.FromResult<SocketResponse?>(null);
    }

    private bool ServerReplies(ChannelEventName eventName) =>
        eventName != ChannelEventName.Broadcast || this.BroadcastOptions?.BroadcastAck == true;

    private static async Task<bool> IsOk(Task<SocketResponse?> sending)
    {
        var reply = await sending.ConfigureAwait(false);
        return reply == null || reply.Payload?.Status == PhoenixStatusOk;
    }

    /// <inheritdoc />
    [ImplementedCapability("realtime.channel.broadcast_http")]
    public Task HttpSendAsync(string eventName, object payload, CancellationToken cancellationToken = default) =>
        this.Socket.HttpSendAsync(this, eventName, payload, null, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("realtime.channel.broadcast_persist")]
    public Task HttpSendPersistedAsync(string eventName, object payload, BroadcastPersistence persistence, CancellationToken cancellationToken = default)
    {
        this.EnsureCanPersist(persistence);
        return this.Socket.HttpSendAsync(this, eventName, payload, persistence, cancellationToken);
    }

    internal void EnsureCanPersist(BroadcastPersistence persistence)
    {
        if (persistence == null)
            throw new ArgumentNullException(nameof(persistence));
        if (!this.Options.IsPrivate)
            throw new RealtimeException("A persisted broadcast needs a private channel.");
    }

    /// <summary>
    /// Awaits a reply for a given <see cref="Channel.Push"/>, resolving with the reply, faulting with a
    /// <see cref="RealtimeException"/> if the push times out first, or cancelled when the caller cancels first.
    ///
    /// Kept as instance methods (rather than local lambdas referencing each other) so there's no
    /// self/mutually-referencing closure over locals that get assigned after the closure is created.
    /// </summary>
    private sealed class PushAwaiter
    {
        private readonly Push push;
        private readonly TaskCompletionSource<SocketResponse?> taskCompletion = new();

        private PushAwaiter(Push push)
        {
            this.push = push;
            this.push.AddMessageReceivedHandler(this.HandleMessageReceived);
            this.push.OnTimeout += this.HandleTimeout;
            if (this.push.Response is SocketResponse reply)
                this.HandleMessageReceived(this.push, reply);
        }

        public static async Task<SocketResponse?> ReplyAsync(Push push, CancellationToken cancellationToken)
        {
            var awaiter = new PushAwaiter(push);
            using var stopWaiting = cancellationToken.Register(() => awaiter.taskCompletion.TrySetCanceled(cancellationToken));
            return await awaiter.taskCompletion.Task.ConfigureAwait(false);
        }

        private void HandleMessageReceived(IRealtimePush<RealtimeChannel, SocketResponse> sender, SocketResponse message)
        {
            this.Detach();
            this.taskCompletion.TrySetResult(message);
        }

        private void HandleTimeout(object sender, EventArgs e)
        {
            this.Detach();
            this.taskCompletion.TrySetException(new RealtimeException("Push Timeout") { Reason = FailureHint.Reason.PushTimeout });
        }

        private void Detach()
        {
            this.push.RemoveMessageReceivedHandler(this.HandleMessageReceived);
            this.push.OnTimeout -= this.HandleTimeout;
        }
    }

    /// <inheritdoc />
    public void Rejoin(int timeoutMs = DefaultTimeout)
    {
        if (this.IsLeaving) return;
        this.SendJoin(timeoutMs);
    }

    /// <summary>
    /// Enqueues a message.
    /// </summary>
    /// <param name="push"></param>
    internal void Enqueue(Push push)
    {
        this.LastPush = push;

        if (this.CanPush)
        {
            this.LastPush.Send();
        }
        else
        {
            this.LastPush.StartTimeout();
            this.buffer.Add(this.LastPush);
        }
    }

    /// <summary>
    /// Generates the Join Push message by merging broadcast, presence, and postgres_changes options.
    /// </summary>
    /// <returns></returns>
    internal Push GenerateJoinPush() => new(this.Socket, this, ChannelEventJoin,
        payload: this.Options.IsPrivate
            ? Channel.JoinPush.ForPrivateChannel(this.BroadcastOptions, this.PresenceOptions, this.PostgresChangesOptions, this.Options.RetrieveAccessToken(), this.postgresChangesWait)
            : Channel.JoinPush.ForPublicChannel(this.BroadcastOptions, this.PresenceOptions, this.PostgresChangesOptions, this.Options.RetrieveAccessToken(), this.postgresChangesWait));

    /// <summary>
    /// Generates an auth push.
    /// </summary>
    /// <returns></returns>
    private Push? GenerateAuthPush()
    {
        var accessToken = this.Options.RetrieveAccessToken();

        if (!string.IsNullOrEmpty(accessToken))
        {
            return new Push(this.Socket, this, ChannelAccessToken, payload: new Dictionary<string, string>
            {
                { "access_token", accessToken! }
            });
        }

        return null;
    }

    /// <summary>
    /// If the channel errors internally (phoenix error, not transport) attempt rejoining.
    /// </summary>
    private void HandleRejoinTimerElapsed()
    {
        if (this.isRejoining) return;
        this.isRejoining = true;

        if (this.State != ChannelState.Closed && this.State != ChannelState.Errored)
            return;

        Debugger.Instance.Log(this, $"Rejoin Timer Elapsed: Attempting to rejoin [{this.Topic}]");

        // Reset join push instance
        this.JoinPush = this.GenerateJoinPush();

        this.Rejoin();
    }

    private void StartRejoinTimer()
    {
        lock (this.rejoinTimerGate)
        {
            if (this.isRejoinTimerRunning) return;
            this.isRejoinTimerRunning = true;
            this.rejoinTimer.Change(this.rejoinInterval, this.rejoinInterval);
        }
    }

    private void StopRejoinTimer()
    {
        lock (this.rejoinTimerGate)
        {
            this.isRejoinTimerRunning = false;
            this.rejoinTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }

    private void NotifyJoined()
    {
        this.NotifyStateChanged(ChannelState.Joined);

        foreach (var push in this.buffer.Where(push => !push.HasReportedTimeout))
            push.Send();
        this.buffer.Clear();
    }

    /// <summary>
    /// Sends the phoenix server a join message.
    /// </summary>
    /// <param name="timeoutMs"></param>
    private void SendJoin(int timeoutMs = DefaultTimeout)
    {
        this.NotifyStateChanged(ChannelState.Joining);

        // Remove handler if exists
        this.JoinPush?.RemoveMessageReceivedHandler(this.HandleJoinResponse);

        this.JoinPush = this.GenerateJoinPush();
        this.JoinPush.AddMessageReceivedHandler(this.HandleJoinResponse);
        this.JoinPush.OnTimeout += this.HandleJoinTimeout;
        this.JoinPush.Resend(this.JoinTimeout(timeoutMs));
    }

    private int JoinTimeout(int timeoutMs) =>
        this.postgresChangesWait != null && this.PostgresChangesOptions.Count > 0 ? this.postgresChangesWait.JoinTimeout(timeoutMs) : timeoutMs;

    private void HandleJoinTimeout(object sender, EventArgs e)
    {
        if (sender != this.JoinPush || !this.IsJoining) return;

        this.NotifyErrorOccurred(new RealtimeException("Push Timeout") { Reason = FailureHint.Reason.PushTimeout });
    }

    /// <summary>
    /// Handles a received join response (received after sending on subscribe/reconnection)
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="message"></param>
    private void HandleJoinResponse(IRealtimePush<RealtimeChannel, SocketResponse> sender, SocketResponse message)
    {
        if (!this.IsJoining) return;
        if (message._event != ChannelEventReply) return;

        var obj = JsonSerializer.Deserialize<SocketResponse<PhoenixResponse>>(message.Json!,
            this.Options.SerializerSettings);
        if (obj?.Payload == null) return;

        obj.Payload.Response?.Change?.ForEach(this.BindIdPostgresChanges);

        switch (obj.Payload.Status)
        {
            // A response was received from the channel
            case PhoenixStatusOk:
                // Disable Rejoin Timeout
                this.StopRejoinTimer();
                this.isRejoining = false;

                var authPush = this.GenerateAuthPush();
                authPush?.Send();

                // If postgres_changes options are specified, we need to wait for a system event
                // that registers a successful subscription (see HandleSocketMessage.System)
                if (this.PostgresChangesOptions.Count == 0)
                    this.NotifyJoined();
                break;
            case PhoenixStatusError:
                this.StopRejoinTimer();
                this.isRejoining = false;

                this.NotifyErrorOccurred(new RealtimeException(message.Json)
                { Reason = FailureHint.Reason.ChannelJoinFailure });
                break;
        }
    }

    /// <summary>
    /// Called when a socket message is received, parses the correct event handler to pass to.
    /// </summary>
    /// <param name="message"></param>
    internal void HandleSocketMessage(SocketResponse message)
    {
        if (message.Ref == this.JoinPush?.Ref)
        {
            this.HandleEndedByServer(message);
            return;
        }

        // If we don't ignore this event we'll end up with double callbacks.
        if (message._event == "*") return;

        this.NotifyMessageReceived(message);

        switch (message.Event)
        {
            // If a channel is subscribed to postgres changes then we have a special case to account for:
            // A system event is emitted after the normal join ACK that says:
            // {"event":"system","payload":{"channel":"public:todos","extension":"postgres_changes","message":"Subscribed to PostgreSQL","status":"ok"}}
            // This switch case emits the join event after this has been received. Other extensions' ok, such as
            // replication ready, do not complete the join.
            case EventType.System:
                if (message.Payload == null) return;

                this.NotifySystemMessage(new SystemMessage(message.Payload.Extension, message.Payload.Status,
                    message.Payload.Message, message.Payload.Channel));

                if (!this.IsJoining) return;

                switch (message.Payload.Status)
                {
                    case PhoenixStatusOk when message.Payload.Extension == ChannelEventPostgresChanges:
                        this.NotifyJoined();
                        break;
                    case PhoenixStatusError:
                        this.NotifyErrorOccurred(new RealtimeException(message.Json)
                        { Reason = FailureHint.Reason.ChannelJoinFailure });
                        break;
                }

                break;
            // Handles Insert, Update, Delete
            case EventType.PostgresChanges:
                var deserialized =
                    JsonSerializer.Deserialize<PostgresChangesResponse>(message.Json!,
                        this.Options.SerializerSettings);

                if (deserialized?.Payload?.Data == null) return;

                deserialized.Json = message.Json;
                deserialized.SerializerSettings = this.Options.SerializerSettings;
                deserialized.PostgrestClient = this.Options.ClientOptions.PostgrestClient;

                // Invoke '*' listener
                this.NotifyPostgresChanges(deserialized.Payload!.Data!.Type, deserialized);

                break;
            case EventType.Broadcast:
                this.BroadcastHandler?.Invoke(this, message);
                break;
            case EventType.PresenceState:
                this.PresenceSync?.Invoke(this, message);
                break;
            case EventType.PresenceDiff:
                this.PresenceDiff?.Invoke(this, message);
                break;
        }
    }

    private void HandleEndedByServer(SocketResponse message)
    {
        if (message._event == ChannelEventClose)
        {
            this.IsSubscribed = false;
            this.NotifyStateChanged(ChannelState.Closed, false);
            this.endPresence?.Invoke();
        }
        else if (message._event == ChannelEventError && (this.IsJoined || this.IsJoining))
            this.NotifyErrorOccurred(new RealtimeException(message.Json));
    }

    /// <summary>
    /// Create a Binding and add to a list
    /// </summary>
    /// <param name="options"></param>
    private void BindPostgresChangesOptions(PostgresChangesOptions options)
    {
        var founded = this.bindings.FirstOrDefault(b => options.Equals(b.Options));
        if (founded != null) return;

        this.bindings.Add(
            new Binding
            {
                Options = options,
            }
        );
    }

    /// <summary>
    /// Try to bind a PostgresChangesHandler to a PostgresChangesOptions
    /// </summary>
    /// <param name="listenType"></param>
    /// <param name="handler"></param>
    private void BindPostgresChangesHandler(ListenType listenType, PostgresChangesHandler handler)
    {
        var founded = this.bindings.FirstOrDefault(b =>
            b.Options?.Event == Core.Helpers.GetMappedToAttr(listenType).Mapping &&
            b.Handler == null
        );
        if (founded != null)
        {
            founded.Handler = handler;
            founded.ListenType = listenType;
            return;
        }

        this.BindPostgresChangesHandlerGeneric(listenType, handler);

    }

    private void BindPostgresChangesHandlerGeneric(ListenType listenType, PostgresChangesHandler handler)
    {
        var founded = this.bindings.FirstOrDefault(b =>
            (b.Options?.Event == Core.Helpers.GetMappedToAttr(listenType).Mapping || b.Options?.Event == "*") &&
            b.Handler == null
        );
        if (founded == null) return;

        founded.Handler = handler;
        founded.ListenType = listenType;
    }

    /// <summary>
    /// Filter the binding list and try to add an id from socket to its binding
    /// </summary>
    /// <param name="joinResponse"></param>
    private void BindIdPostgresChanges(PhoenixPostgresChangeResponse joinResponse)
    {
        var founded = this.bindings.Where(b => b.Options != null &&
                                               b.Options.Event == joinResponse.EventName &&
                                               b.Options.Table == joinResponse.Table &&
                                               b.Options.Schema == joinResponse.Schema &&
                                               b.Options.Filter == joinResponse.Filter);
        foreach (var binding in founded)
            binding.Id = joinResponse.Id;
    }

    /// <summary>
    /// Try to invoke the handler properly based on event type and socket response
    /// </summary>
    /// <param name="eventType"></param>
    /// <param name="response"></param>
    private void InvokeProperlyHandlerFromBind(ListenType eventType, PostgresChangesResponse response)
    {
        this.bindings.ToList().ForEach(binding =>
        {
            if (binding.ListenType != eventType && binding.ListenType != ListenType.All) return;
            if (binding.Options == null || response.Payload == null || binding.Handler == null) return;

            if (response.Payload.Ids.Contains(binding.Id)) binding.Handler.Invoke(this, response);
        });
    }

    /// <summary>
    /// Remove handler from binding
    /// </summary>
    /// <param name="eventType"></param>
    /// <param name="handler"></param>
    private void RemovePostgresChangesFromBinding(ListenType eventType, PostgresChangesHandler handler)
    {
        var binding = this.bindings.FirstOrDefault(b => b.Handler == handler && b.ListenType == eventType);
        if (binding == null) return;
        this.bindings.Remove(binding);
    }
}
