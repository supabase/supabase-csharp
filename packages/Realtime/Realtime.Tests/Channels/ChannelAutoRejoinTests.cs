using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Realtime.Tests.Support;
using Supabase.Realtime;
using Supabase.Realtime.Exceptions;
using static Supabase.Realtime.Constants;

namespace Realtime.Tests.Channels;

/// <summary>
///     A subscribed channel that fails while its socket stays open joins again by itself, waiting longer after each failed attempt.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class ChannelAutoRejoinTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private readonly FakeWebsocketClient socket = new() { OpenOnStart = true, AnswerHeartbeats = true };
    private readonly FakeTimeProvider clock = new();
    private Client client = null!;
    private RealtimeChannel channel = null!;

    private int JoinsSent => this.socket.Sent.Count(frame => frame.Contains("phx_join"));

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
    public async Task Channel_ShouldWaitLongerBeforeEachRejoin_GivenItKeepsCrashing()
    {
        await this.Join();
        foreach (var seconds in new[] { 1, 2, 5, 10, 10 })
        {
            this.Crash();
            this.ShouldRejoinAfter(TimeSpan.FromSeconds(seconds));
        }
    }

    [TestMethod]
    public async Task Channel_ShouldStartOverWithTheShortestDelay_GivenARejoinSucceeded()
    {
        await this.Join();
        this.Crash();
        this.ShouldRejoinAfter(TimeSpan.FromSeconds(1));
        this.AnswerJoin();
        this.Crash();
        this.ShouldRejoinAfter(TimeSpan.FromSeconds(1));
    }

    [TestMethod]
    public async Task Channel_ShouldRejoin_GivenTheRejoinTimesOut()
    {
        await this.Join();
        this.Crash();
        this.ShouldRejoinAfter(TimeSpan.FromSeconds(1));
        this.clock.Advance(TimeSpan.FromMilliseconds(DefaultTimeout));
        this.ShouldRejoinAfter(TimeSpan.FromSeconds(2));
    }

    [TestMethod]
    public async Task Channel_ShouldWaitThirtySeconds_GivenTheRejoinIsRateLimited()
    {
        await this.Join();
        this.Crash();
        this.ShouldRejoinAfter(TimeSpan.FromSeconds(1));
        this.AnswerJoin("error", """{"reason":"ChannelRateLimitReached: Too many channels"}""");
        this.ShouldRejoinAfter(TimeSpan.FromSeconds(30));
    }

    [TestMethod]
    public async Task Channel_ShouldNotWaitThirtySeconds_GivenOnlyItsTopicNamesARateLimit()
    {
        this.channel = this.client.Channel("RateLimitReached");
        await this.Join();
        this.Crash();
        this.ShouldRejoinAfter(TimeSpan.FromSeconds(1));
        this.AnswerJoin("error", """{"reason":"Unauthorized: You do not have permissions to read from this Channel topic: RateLimitReached"}""");
        this.ShouldRejoinAfter(TimeSpan.FromSeconds(2));
    }

    [TestMethod]
    public async Task Channel_ShouldNotRejoin_GivenItWasUnsubscribedDuringTheDelay()
    {
        await this.Join();
        this.Crash();
        this.channel.Unsubscribe();
        this.ShouldNotRejoin();
    }

    [TestMethod]
    public async Task Channel_ShouldNotRejoin_GivenTheSocketIsDown()
    {
        await this.Join();
        this.Crash();
        this.socket.IsRunning = false;
        this.clock.Advance(TimeSpan.FromSeconds(1));
        this.channel.State.Should().Be(ChannelState.Errored, "the reconnect rejoins it");
    }

    [TestMethod]
    public async Task Channel_ShouldStartOverWithTheShortestDelay_GivenTheSocketReconnected()
    {
        await this.Join();
        this.Crash();
        this.ShouldRejoinAfter(TimeSpan.FromSeconds(1));
        this.socket.RecoverFromLostConnection();
        this.Crash();
        this.ShouldRejoinAfter(TimeSpan.FromSeconds(1));
    }

    [TestMethod]
    public async Task Channel_ShouldNotRejoin_GivenItsFirstJoinWasRejected()
    {
        var subscribing = this.channel.Subscribe();
        this.AnswerJoin("error");
        await subscribing.Awaiting(join => join.WaitAsync(Patience)).Should().ThrowAsync<RealtimeException>();
        this.ShouldNotRejoin();
    }

    [TestMethod]
    public async Task Channel_ShouldJoinOnce_GivenASubscribeDuringTheDelay()
    {
        await this.Join();
        this.Crash();
        _ = this.channel.Subscribe();
        var sent = this.JoinsSent;
        this.clock.Advance(TimeSpan.FromSeconds(1));
        this.JoinsSent.Should().Be(sent, "Subscribe has already sent the join");
    }

    private async Task Join()
    {
        var subscribing = this.channel.Subscribe();
        this.AnswerJoin();
        await subscribing.WaitAsync(Patience);
    }

    private void AnswerJoin(string status = "ok", string response = "{}") =>
        this.socket.Reply(this.channel.Topic, this.channel.JoinPush!.Ref, status, response);

    private void Crash() =>
        this.socket.Receive($$"""{"topic":"{{this.channel.Topic}}","event":"phx_error","ref":"{{this.channel.JoinPush!.Ref}}","payload":{} }""");

    private void ShouldRejoinAfter(TimeSpan delay)
    {
        var sent = this.JoinsSent;
        this.clock.Advance(delay - TimeSpan.FromTicks(1));
        this.JoinsSent.Should().Be(sent, $"the next attempt waits {delay}");
        this.clock.Advance(TimeSpan.FromTicks(1));
        this.JoinsSent.Should().Be(sent + 1, $"{delay} have passed");
    }

    private void ShouldNotRejoin()
    {
        var sent = this.JoinsSent;
        this.clock.Advance(TimeSpan.FromMinutes(1));
        this.JoinsSent.Should().Be(sent);
    }
}
