using System;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Realtime.Tests.Models;
using Realtime.Tests.Support;
using Supabase.Realtime;
using Supabase.Realtime.Exceptions;
using Supabase.Realtime.PostgresChanges;
using static Supabase.Realtime.Constants;

namespace Realtime.Tests.Channels;

/// <summary>
///     What a channel does when the server closes it or reports that it crashed, on a socket that stays open.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class ChannelEndedByServerTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private readonly FakeWebsocketClient socket = new() { OpenOnStart = true };
    private readonly FakeTimeProvider clock = new();
    private Client client = null!;
    private RealtimeChannel channel = null!;

    [TestInitialize]
    public async Task Connect()
    {
        this.client = new Client("ws://localhost/socket", new ClientOptions { WebSocketFactory = new FakeWebSocketFactory(this.socket), TimeProvider = this.clock });
        await this.client.ConnectAsync();
        this.channel = this.client.Channel("room");
    }

    [TestCleanup]
    public void Disconnect() => this.client.Disconnect();

    [TestMethod]
    public async Task Channel_ShouldClose_GivenTheServerClosesIt()
    {
        await this.Join();
        this.ReceiveForTheJoin("phx_close");
        using var scope = new AssertionScope();
        this.channel.State.Should().Be(ChannelState.Closed);
        this.channel.IsSubscribed.Should().BeFalse("a channel the server closed must not rejoin when the socket reconnects");
    }

    [TestMethod]
    public async Task Channel_ShouldReportTheError_GivenItCrashedOnTheServer()
    {
        string? reported = null;
        this.channel.AddErrorHandler((_, error) => reported = error.Message);
        await this.Join();
        this.ReceiveForTheJoin("phx_error");
        using var scope = new AssertionScope();
        this.channel.State.Should().Be(ChannelState.Errored);
        reported.Should().Contain("channel_crash");
    }

    [TestMethod]
    [DataRow("phx_close")]
    [DataRow("phx_error")]
    public async Task Channel_ShouldStayJoined_GivenAnEventForAnEarlierJoin(string eventName)
    {
        await this.Join();
        this.Receive(eventName, "an-earlier-join");
        this.channel.State.Should().Be(ChannelState.Joined);
    }

    [TestMethod]
    [DataRow("phx_close")]
    [DataRow("phx_error")]
    public async Task Subscribe_ShouldJoinAgain_GivenTheServerEndedTheChannel(string eventName)
    {
        await this.Join();
        this.ReceiveForTheJoin(eventName);
        var secondJoin = this.socket.SentFrame("phx_join", 2);
        _ = this.channel.Subscribe();
        await secondJoin.Awaiting(frame => frame).Should().CompleteWithinAsync(Patience);
    }

    [TestMethod]
    public async Task Subscribe_ShouldFail_GivenTheServerClosesTheChannelDuringTheJoin()
    {
        var subscribing = this.channel.Subscribe();
        this.ReceiveForTheJoin("phx_close");
        var act = () => subscribing.WaitAsync(Patience);
        (await act.Should().ThrowAsync<RealtimeException>()).Which.Reason.Should().Be(FailureHint.Reason.ChannelJoinFailure);
    }

    [TestMethod]
    public async Task MessageHandler_ShouldNotBeCalled_GivenTheServerClosesTheChannel()
    {
        var messages = 0;
        this.channel.AddMessageReceivedHandler((_, _) => messages++);
        await this.Join();
        this.ReceiveForTheJoin("phx_close");
        messages.Should().Be(0, "the join's own frames are not channel messages");
    }

    [TestMethod]
    public async Task Channel_ShouldRejoin_GivenAReconnectAfterItCrashed()
    {
        await this.Join();
        this.ReceiveForTheJoin("phx_error");
        var rejoin = this.socket.SentFrame("phx_join", 2);
        this.socket.RecoverFromLostConnection();
        await rejoin.Awaiting(frame => frame).Should().CompleteWithinAsync(Patience);
    }

    [TestMethod]
    public void Subscribe_ShouldFail_GivenACrashAfterThePostgresJoinReply()
    {
        this.channel.OnPostgresChange((_, _) => { }, PostgresChangesOptions.ListenType.Inserts, new PostgresChangesFilter { Table = "todos" });
        var subscribing = this.channel.Subscribe(500);
        this.socket.Reply(this.channel.Topic, this.channel.JoinPush!.Ref, response: """{"postgres_changes":[{"id":7,"event":"INSERT","schema":"public","table":"todos"}]}""");
        this.ReceiveForTheJoin("phx_error");
        using var scope = new AssertionScope();
        this.channel.State.Should().Be(ChannelState.Errored);
        subscribing.IsFaulted.Should().BeTrue("the channel crashed before the server confirmed postgres_changes");
    }

    [TestMethod]
    public async Task Subscribe_ShouldRejectBothCalls_GivenTheServerRejectsTheRetry()
    {
        await this.Join();
        this.ReceiveForTheJoin("phx_error");
        var firstRetry = this.channel.Subscribe();
        var secondRetry = this.channel.Subscribe();
        this.socket.Reply(this.channel.Topic, this.channel.JoinPush!.Ref, "error");
        await firstRetry.Awaiting(join => join.WaitAsync(Patience)).Should().ThrowAsync<RealtimeException>();
        await secondRetry.Awaiting(join => join.WaitAsync(Patience)).Should().ThrowAsync<RealtimeException>();
    }

    [TestMethod]
    public async Task Subscribe_ShouldCompleteAtOnce_GivenTheChannelIsJoined()
    {
        await this.Join();
        this.channel.Subscribe().IsCompletedSuccessfully.Should().BeTrue("there is no join to wait for");
    }

    [TestMethod]
    public async Task Presence_ShouldClearState_GivenAServerClose()
    {
        var presence = this.channel.Register<PresenceExample>("me");
        await this.Join();
        this.socket.Receive("""{"topic":"realtime:room","event":"presence_state","ref":"s1","payload":{"user-1":{"metas":[{"phx_ref":"r1","time":"2023-09-01T10:00:00Z"}]}}}""");
        presence.CurrentState.Should().ContainKey("user-1");
        this.ReceiveForTheJoin("phx_close");
        presence.CurrentState.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Subscribe_ShouldStayJoined_GivenARetryFromTheCloseHandler()
    {
        Task<Supabase.Realtime.Interfaces.IRealtimeChannel>? retry = null;
        this.channel.AddStateChangedHandler((_, state) =>
        {
            if (state == ChannelState.Closed && retry == null)
                retry = this.channel.Subscribe();
        });
        var original = this.channel.Subscribe(500);
        this.ReceiveForTheJoin("phx_close");
        await original.Awaiting(join => join.WaitAsync(Patience)).Should().ThrowAsync<RealtimeException>();
        this.socket.Reply(this.channel.Topic, this.channel.JoinPush!.Ref);
        await retry!.WaitAsync(Patience);
        this.clock.Advance(TimeSpan.FromSeconds(1));
        this.channel.State.Should().Be(ChannelState.Joined, "the previous join's timeout must not affect its replacement");
    }

    [TestMethod]
    public async Task Subscribe_ShouldWaitForTheLatestJoin_GivenAnEarlierJoinTimesOut()
    {
        var subscribing = this.channel.Subscribe(500);
        this.channel.Rejoin();
        this.clock.Advance(TimeSpan.FromSeconds(1));
        subscribing.IsCompleted.Should().BeFalse("the latest join can still be answered");
        this.clock.Advance(TimeSpan.FromMilliseconds(DefaultTimeout));
        var act = () => subscribing.WaitAsync(Patience);
        (await act.Should().ThrowAsync<RealtimeException>().WithMessage("Push Timeout")).Which.Reason.Should().Be(FailureHint.Reason.PushTimeout);
    }

    [TestMethod]
    public void Channel_ShouldStayClosed_GivenItsJoinTimesOutAfterUnsubscribe()
    {
        _ = this.channel.Subscribe(500);
        this.channel.Unsubscribe();
        this.clock.Advance(TimeSpan.FromSeconds(1));
        this.channel.State.Should().Be(ChannelState.Closed);
    }

    private async Task Join()
    {
        var subscribing = this.channel.Subscribe();
        this.socket.Reply(this.channel.Topic, this.channel.JoinPush!.Ref);
        await subscribing.WaitAsync(Patience);
    }

    private void ReceiveForTheJoin(string eventName) => this.Receive(eventName, this.channel.JoinPush!.Ref!);

    private void Receive(string eventName, string reference) =>
        this.socket.Receive($$$"""{"topic":"{{{this.channel.Topic}}}","event":"{{{eventName}}}","ref":"{{{reference}}}","payload":{"reason":"channel_crash"}}""");
}
