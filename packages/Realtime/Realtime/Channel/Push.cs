using System;
using System.Threading;
using Supabase.Realtime.Interfaces;
using Supabase.Realtime.Socket;

namespace Supabase.Realtime.Channel;

/// <summary>
/// A message sent on a channel. It pairs the message with the server's reply, raises <see cref="OnTimeout"/> when
/// no reply arrives in time, and can be sent again.
/// </summary>
public class Push : IRealtimePush<RealtimeChannel, SocketResponse>
{
    /// <inheritdoc />
    public bool IsSent { get; private set; }

    /// <inheritdoc />
    public event EventHandler? OnTimeout;

    /// <inheritdoc />
    public IRealtimeSocketResponse? Response { get; private set; }

    /// <inheritdoc />
    public RealtimeChannel Channel { get; }

    private string? Type { get; }

    /// <inheritdoc />
    public string EventName { get; }

    /// <inheritdoc />
    public object? Payload { get; }

    /// <inheritdoc />
    public SocketRequest? Message { get; private set; }

    /// <inheritdoc />
    public string? Ref { get; private set; }

    internal bool HasReportedTimeout { get; private set; }

    private string? msgRefEvent;
    private int timeoutMs;
    private readonly ITimer timer;

    private IRealtimeSocket Socket => this.Channel.Socket;

    /// <summary>
    /// Handlers for notifications of message events.
    /// </summary>
    private readonly HandlerCollection<IRealtimePush<RealtimeChannel, SocketResponse>.MessageEventHandler> messageEventHandlers = new();

    /// <summary>
    /// Initializes a push without sending it. Prefer <see cref="RealtimeChannel.Push"/>, which also sends it.
    /// </summary>
    /// <param name="socket">The socket to listen on for the reply. The push is sent through the channel's socket.</param>
    /// <param name="channel">The channel the push is sent on.</param>
    /// <param name="eventName">The event name.</param>
    /// <param name="type">The message type, or null to leave it out.</param>
    /// <param name="payload">The payload, serialized to JSON.</param>
    /// <param name="timeoutMs">How long to wait for the server's reply, in milliseconds.</param>
    public Push(IRealtimeSocket socket, RealtimeChannel channel, string eventName, string? type = null,
        object? payload = null, int timeoutMs = Constants.DefaultTimeout)
    {
        this.timeoutMs = timeoutMs;
        this.timer = channel.Options.ClientOptions.TimeProvider.CreateTimer(_ => Debugger.Instance.Guard(this, this.HandleTimeoutElapsed), null,
            Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        this.Channel = channel;
        this.Type = type;
        this.EventName = eventName;
        this.Payload = payload;

        socket.AddMessageReceivedHandler(this.HandleSocketMessageReceived);
    }

    /// <inheritdoc />
    public void Resend(int timeoutMs = Constants.DefaultTimeout)
    {
        this.timeoutMs = timeoutMs;
        this.Ref = null;
        this.msgRefEvent = null;

        this.IsSent = false;
        this.Send();
    }

    /// <inheritdoc />
    public void Send()
    {
        this.StartTimeout();
        this.IsSent = true;

        this.Message = new SocketRequest
        {
            Topic = this.Channel.Topic,
            Type = this.Type,
            Event = this.EventName,
            Payload = this.Payload,
            Ref = this.Ref,
            JoinRef = this.Channel.JoinPush?.Ref,
        };

        this.Socket.Push(this.Message);
    }

    /// <summary>
    /// Keeps an internal one-shot timer, on <see cref="ClientOptions.TimeProvider"/>, for raising an event if
    /// this message is not responded to. Restarting it resets the countdown.
    /// </summary>
    internal void StartTimeout()
    {
        this.Socket.AddMessageReceivedHandler(this.HandleSocketMessageReceived);
        this.Ref = this.Socket.MakeMsgRef();
        this.msgRefEvent = this.Socket.ReplyEventName(this.Ref);
        this.timer.Change(TimeSpan.FromMilliseconds(this.timeoutMs), Timeout.InfiniteTimeSpan);
    }

    /// <summary>
    /// Handles when a socket message is received for this push.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="message"></param>
    private void HandleSocketMessageReceived(IRealtimeSocket sender, SocketResponse message)
    {
        if (message.Ref is null || message.Ref != this.Ref) return;

        this.CancelTimeout();
        this.Response = message;
        this.NotifyMessageReceived(message);

        sender.RemoveMessageReceivedHandler(this.HandleSocketMessageReceived);
    }

    /// <inheritdoc />
    public void AddMessageReceivedHandler(IRealtimePush<RealtimeChannel, SocketResponse>.MessageEventHandler handler)
        => this.messageEventHandlers.Add(handler);

    /// <inheritdoc />
    public void RemoveMessageReceivedHandler(IRealtimePush<RealtimeChannel, SocketResponse>.MessageEventHandler handler)
        => this.messageEventHandlers.Remove(handler);

    /// <summary>
    /// Notifies all listeners that the socket has received a message
    /// </summary>
    /// <param name="messageResponse"></param>
    private void NotifyMessageReceived(SocketResponse messageResponse)
    {
        foreach (var handler in this.messageEventHandlers.Snapshot())
            handler.Invoke(this, messageResponse);
    }

    /// <inheritdoc />
    public void ClearMessageReceivedHandler() =>
        this.messageEventHandlers.Clear();

    private void HandleTimeoutElapsed()
    {
        this.Socket.RemoveMessageReceivedHandler(this.HandleSocketMessageReceived);
        this.HasReportedTimeout = OnTimeout != null;
        if (this.Message != null)
            this.Message.HasReportedTimeout = this.HasReportedTimeout;
        OnTimeout?.Invoke(this, null);
    }

    private void CancelTimeout() => this.timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
}
