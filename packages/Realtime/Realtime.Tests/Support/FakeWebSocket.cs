using System;
using System.Buffers;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Reactive.Subjects;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Realtime;
using Supabase.Realtime.Sockets;
using Websocket.Client;

namespace Realtime.Tests.Support;

internal sealed class FakeWebSocketFactory(params IWebsocketClient[] clients) : IWebSocketFactory
{
    private int created;

    public Uri? CreatedUri { get; private set; }
    public Func<Dictionary<string, string>>? HeadersProvider { get; private set; }

    public IWebsocketClient Create(Uri uri, Func<Dictionary<string, string>> headers)
    {
        this.CreatedUri = uri;
        this.HeadersProvider = headers;
        return clients[Math.Min(this.created++, clients.Length - 1)];
    }
}

/// <summary>Implements only the <see cref="IWebsocketClient"/> members <see cref="RealtimeSocket"/> actually touches; the rest are unreachable from these tests and throw if hit.</summary>
internal sealed class FakeWebsocketClient : IWebsocketClient
{
    public int StartOrFailCallCount { get; private set; }
    public bool IsRunning { get; set; }
    public bool IsReconnectionEnabled { get; set; } = true;

    public IObservable<ResponseMessage> MessageReceived => this.messageReceived;
    public IObservable<ReconnectionInfo> ReconnectionHappened => this.reconnectionHappened;
    public IObservable<DisconnectionInfo> DisconnectionHappened => this.disconnectionHappened;

    private readonly Subject<ResponseMessage> messageReceived = new();
    private readonly Subject<ReconnectionInfo> reconnectionHappened = new();
    private readonly Subject<DisconnectionInfo> disconnectionHappened = new();

    public TimeSpan? ReconnectTimeout { get; set; }
    public TimeSpan? ErrorReconnectTimeout { get; set; }

    /// <summary>When set, <c>StartOrFail</c> reports the client as connected.</summary>
    public bool OpenOnStart { get; init; }

    /// <summary>When set, <c>StartOrFail</c> waits for it to complete, then reports the client as connected, like a handshake in flight.</summary>
    public TaskCompletionSource? Handshake { get; init; }

    public async Task StartOrFail()
    {
        this.StartOrFailCallCount++;
        if (this.Handshake != null)
            await this.Handshake.Task.ConfigureAwait(false);
        if (this.OpenOnStart || this.Handshake != null)
        {
            this.IsRunning = true;
            this.reconnectionHappened.OnNext(ReconnectionInfo.Create(ReconnectionType.Initial));
        }
    }

    public Task<bool> Stop(WebSocketCloseStatus status, string reason)
    {
        this.IsRunning = false;
        this.Stopped.TrySetResult();
        return Task.FromResult(true);
    }

    /// <summary>Completes when the socket closes the connection.</summary>
    public TaskCompletionSource Stopped { get; } = new();

    /// <summary>Completes when the socket sends its first frame, the heartbeat that starts on open.</summary>
    public TaskCompletionSource FirstSend { get; } = new();

    /// <summary>When set, every heartbeat gets its reply, as from a healthy server.</summary>
    public bool AnswerHeartbeats { get; set; }

    /// <summary>The status of those heartbeat replies.</summary>
    public string HeartbeatReplyStatus { get; init; } = "ok";

    /// <summary>Completes when the socket forces a reconnect.</summary>
    public TaskCompletionSource Reconnected { get; } = new();

    /// <summary>How many times the socket forced a reconnect.</summary>
    public int ReconnectCallCount { get; private set; }

    /// <summary>When set, every channel join gets an <c>ok</c> reply, as from a server that authorizes it.</summary>
    public bool AnswerJoins { get; init; }

    /// <summary>When set, every broadcast gets an <c>ok</c> reply, as from a server that acknowledges it.</summary>
    public bool AnswerBroadcasts { get; init; }

    /// <summary>Heartbeats sent so far, counted once any reply to them has been delivered.</summary>
    public int HeartbeatsSent => this.heartbeatsSent;

    private int heartbeatsSent;

    private readonly List<SentFrameWaiter> sentFrameWaiters = new();
    private readonly Dictionary<string, int> sentFrameCounts = new();
    private bool speaksArrays;

    /// <summary>Every text frame sent, in order.</summary>
    public List<string> Sent { get; } = new();

    public bool Send(string message)
    {
        lock (this.Sent)
            this.Sent.Add(message);
        this.FirstSend.TrySetResult();
        this.speaksArrays = JsonNode.Parse(message) is JsonArray;
        var frame = AsObject(message);
        var eventName = (string?) frame["event"];
        if (this.AnswerHeartbeats && eventName == "heartbeat")
            this.Reply("phoenix", (string?) frame["ref"], this.HeartbeatReplyStatus);
        if (this.AnswerJoins && eventName == "phx_join")
            this.Reply((string) frame["topic"]!, (string?) frame["ref"]);
        if (this.AnswerBroadcasts && eventName == "broadcast")
            this.Reply((string) frame["topic"]!, (string?) frame["ref"]);
        if (eventName == "heartbeat")
            Interlocked.Increment(ref this.heartbeatsSent);
        this.Record(eventName ?? string.Empty, message);
        return true;
    }

    /// <summary>Completes with the first binary frame the socket sends.</summary>
    public TaskCompletionSource<byte[]> SentBinary { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public bool Send(byte[] message) => this.SentBinary.TrySetResult(message);

    /// <summary>Completes with the <paramref name="occurrence" />-th frame (1-based) the socket sends with <paramref name="eventName" />, read as a protocol 1.0.0 message.</summary>
    public async Task<JsonNode> SentFrame(string eventName, int occurrence) => AsObject(await this.SentText(eventName, occurrence));

    /// <summary>Completes with the text of the <paramref name="occurrence" />-th frame (1-based) the socket sends with <paramref name="eventName" />, as written to the wire.</summary>
    public Task<string> SentText(string eventName, int occurrence)
    {
        var waiter = new SentFrameWaiter(eventName, occurrence, new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously));
        lock (this.sentFrameWaiters)
            this.sentFrameWaiters.Add(waiter);
        return waiter.Text.Task;
    }

    private void Record(string eventName, string text)
    {
        lock (this.sentFrameWaiters)
        {
            var occurrence = this.sentFrameCounts[eventName] = this.sentFrameCounts.GetValueOrDefault(eventName) + 1;
            foreach (var waiter in this.sentFrameWaiters.FindAll(waiter => waiter.EventName == eventName && waiter.Occurrence == occurrence))
                waiter.Text.TrySetResult(text);
        }
    }

    private sealed record SentFrameWaiter(string EventName, int Occurrence, TaskCompletionSource<string> Text);

    private static JsonNode AsObject(string text)
    {
        var frame = JsonNode.Parse(text)!;
        return frame is JsonArray array
            ? new JsonObject { ["join_ref"] = array[0]?.DeepClone(), ["ref"] = array[1]?.DeepClone(), ["topic"] = array[2]?.DeepClone(), ["event"] = array[3]?.DeepClone(), ["payload"] = array[4]?.DeepClone() }
            : frame;
    }

    /// <summary>Delivers the server's reply to the frame sent with <paramref name="reference" />, in the protocol version the socket last wrote.</summary>
    public void Reply(string topic, string? reference, string status = "ok", string response = "{}") =>
        this.Receive((this.speaksArrays
                ? """[null,"REF","TOPIC","phx_reply",{"status":"STATUS","response":RESPONSE}]"""
                : """{"topic":"TOPIC","event":"phx_reply","ref":"REF","payload":{"status":"STATUS","response":RESPONSE}}""")
            .Replace("TOPIC", topic).Replace("REF", reference).Replace("STATUS", status).Replace("RESPONSE", response));

    public Task Reconnect()
    {
        this.ReconnectCallCount++;
        this.Reconnected.TrySetResult();
        return Task.CompletedTask;
    }

    /// <summary>Reports that a lost connection is back, as the real client does once it has reconnected.</summary>
    public void RecoverFromLostConnection() => this.reconnectionHappened.OnNext(ReconnectionInfo.Create(ReconnectionType.Lost));

    /// <summary>Delivers a frame as if the server had sent it.</summary>
    public void Receive(string json) => this.messageReceived.OnNext(ResponseMessage.TextMessage(json));

    /// <summary>Delivers a binary frame as if the server had sent it.</summary>
    public void ReceiveBinary(byte[] frame) => this.messageReceived.OnNext(ResponseMessage.BinaryMessage(frame));

    /// <summary>Reports a connection failure as if the transport had dropped with an error.</summary>
    public void Fail(Exception exception, DisconnectionType type = DisconnectionType.Error) =>
        this.disconnectionHappened.OnNext(DisconnectionInfo.Create(type, null, exception));

    public void Dispose() { }

    // Unused by RealtimeSocket, not exercised by these tests.
    public Uri Url { get; set; } = new("ws://localhost/unused");
    public TimeSpan ConnectTimeout { get; set; }
    public TimeSpan? LostReconnectTimeout { get; set; }
    public string? Name { get; set; }
    public bool IsStarted => this.IsRunning;
    public bool TextSenderRunning => throw new NotImplementedException();
    public bool BinarySenderRunning => throw new NotImplementedException();
    public bool IsInsideLock => throw new NotImplementedException();
    public bool IsTextMessageConversionEnabled { get; set; }
    public bool IsStreamDisposedAutomatically { get; set; }
    public Encoding? MessageEncoding { get; set; } = Encoding.UTF8;
    public ClientWebSocket NativeClient => throw new NotImplementedException();
    public Task Start() => throw new NotImplementedException();
    public Task<bool> StopOrFail(WebSocketCloseStatus status, string reason) => throw new NotImplementedException();
    public Task ReconnectOrFail() => throw new NotImplementedException();
    public bool Send(ArraySegment<byte> message) => throw new NotImplementedException();
    public bool Send(ReadOnlySequence<byte> message) => throw new NotImplementedException();
    public Task SendInstant(string message) => throw new NotImplementedException();
    public Task SendInstant(byte[] message) => throw new NotImplementedException();
    public bool SendAsText(byte[] message) => throw new NotImplementedException();
    public bool SendAsText(ArraySegment<byte> message) => throw new NotImplementedException();
    public bool SendAsText(ReadOnlySequence<byte> message) => throw new NotImplementedException();
    public void StreamFakeMessage(ResponseMessage message) => throw new NotImplementedException();
}
