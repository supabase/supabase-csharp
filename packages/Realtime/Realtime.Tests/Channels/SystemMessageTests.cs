using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Realtime.Tests.Support;
using Supabase.Realtime;
using Supabase.Realtime.Interfaces;
using Supabase.Realtime.Models;
using Supabase.Realtime.PostgresChanges;

namespace Realtime.Tests.Channels;

/// <summary>
///     The server's <c>system</c> frames reach a channel's system message handlers, and only the postgres_changes
///     one completes a join that waits for its listeners.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class SystemMessageTests
{
    private const string ReplicationReady = """{"topic":"realtime:room","event":"system","ref":null,"payload":{"extension":"system","status":"ok","message":"Replication connection established","channel":"room"}}""";
    private const string PostgresChangesSubscribed = """{"topic":"realtime:room","event":"system","ref":null,"payload":{"extension":"postgres_changes","status":"ok","message":"Subscribed to PostgreSQL","channel":"room"}}""";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private readonly FakeWebsocketClient socket = new() { OpenOnStart = true };
    private Client client = null!;
    private RealtimeChannel channel = null!;

    [TestInitialize]
    public async Task Connect()
    {
        this.client = new Client("ws://localhost/socket", new ClientOptions { WebSocketFactory = new FakeWebSocketFactory(this.socket) });
        await this.client.ConnectAsync();
        // Until the first heartbeat is out, the socket takes frames with a null ref for heartbeat replies.
        await this.socket.FirstSend.Task;
        this.channel = this.client.Channel("room");
    }

    [TestCleanup]
    public void Disconnect() => this.client.Disconnect();

    [TestMethod]
    public async Task SystemMessageHandler_ShouldGetTheMessage_GivenASystemFrame()
    {
        SystemMessage? heard = null;
        this.channel.AddSystemMessageHandler((_, message) => heard = message);
        await this.JoinAsync();

        this.socket.Receive(ReplicationReady);

        (heard!.Extension, heard.Status, heard.Message, heard.Channel).Should().Be(("system", "ok", "Replication connection established", "room"));
    }

    [TestMethod]
    public async Task SystemMessageHandler_ShouldNotBeCalled_GivenItWasRemoved()
    {
        var calls = 0;
        IRealtimeChannel.SystemMessageHandler handler = (_, _) => calls++;
        this.channel.AddSystemMessageHandler(handler);
        this.channel.RemoveSystemMessageHandler(handler);
        await this.JoinAsync();

        this.socket.Receive(ReplicationReady);

        calls.Should().Be(0, "a removed handler is not notified");
    }

    [TestMethod]
    public async Task SystemMessageHandler_ShouldNotBeCalled_GivenTheHandlersWereCleared()
    {
        var calls = 0;
        this.channel.AddSystemMessageHandler((_, _) => calls++);
        this.channel.ClearSystemMessageHandlers();
        await this.JoinAsync();

        this.socket.Receive(ReplicationReady);

        calls.Should().Be(0, "a cleared handler is not notified");
    }

    [TestMethod]
    public async Task Subscribe_ShouldWaitForPostgresChanges_GivenReplicationReadyFirst()
    {
        var heard = new List<string?>();
        this.channel.AddSystemMessageHandler((_, message) => heard.Add(message.Extension));
        this.channel.OnPostgresChange((_, _) => { }, PostgresChangesOptions.ListenType.Inserts, new PostgresChangesFilter { Table = "todos" });
        var subscribing = this.channel.Subscribe();
        this.socket.Reply(this.channel.Topic, this.channel.JoinPush!.Ref, response: """{"postgres_changes":[{"id":7,"event":"INSERT","schema":"public","table":"todos"}]}""");

        this.socket.Receive(ReplicationReady);
        this.channel.IsJoining.Should().BeTrue("replication ready is not the postgres_changes subscription the join waits for");
        heard.Should().Equal(new[] { "system" }, "a handler hears system messages while the join is pending");

        this.socket.Receive(PostgresChangesSubscribed);
        await subscribing.Awaiting(join => join).Should().CompleteWithinAsync(Patience);
        heard.Should().Equal("system", "postgres_changes");
    }

    private async Task JoinAsync()
    {
        var subscribing = this.channel.Subscribe();
        this.socket.Reply(this.channel.Topic, this.channel.JoinPush!.Ref);
        await subscribing;
    }
}
