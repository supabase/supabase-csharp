using System;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Realtime.Tests.Support;
using Supabase.Realtime;
using Supabase.Realtime.Exceptions;
using Supabase.Realtime.PostgresChanges;
using static Supabase.Realtime.Constants;
using static Supabase.Realtime.PostgresChanges.PostgresChangesOptions;

namespace Realtime.Tests.PostgresChanges;

/// <summary>
///     <see cref="RealtimeChannel.WaitForPostgresChanges()" /> asks the server to hold the join reply until the
///     postgres_changes listeners stream: the join outlasts the server's wait and its backoff, a timeout that is not
///     whole milliseconds is rejected, and a rejected join fails Subscribe with the server's reason.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class PostgresChangesWaitTests
{
    private const int ServerDefaultWaitMs = 15_000;
    private const int RejectionBackoffMarginMs = 10_000;
    private const int ShortWaitMs = 5_000;
    private const int LongWaitMs = 30_000;
    private const int LongerSubscribeTimeoutMs = 60_000;
    private const string NotAPositiveWholeNumberOfMilliseconds = "The timeout of a postgres_changes wait must be a positive whole number of milliseconds.*";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private readonly FakeTimeProvider clock = new();
    private readonly FakeWebsocketClient socket = new() { OpenOnStart = true, AnswerHeartbeats = true };
    private Client client = null!;
    private RealtimeChannel channel = null!;

    [TestInitialize]
    public async Task Connect()
    {
        this.client = new Client("ws://localhost/socket",
            new ClientOptions { WebSocketFactory = new FakeWebSocketFactory(this.socket), HeartbeatInterval = TimeSpan.FromDays(1), TimeProvider = this.clock });
        await this.client.ConnectAsync();
        this.channel = this.client.Channel("todos");
    }

    [TestCleanup]
    public void Disconnect() => this.client.Disconnect();

    [TestMethod]
    public void Subscribe_ShouldOutlastTheServerDefaultWait()
    {
        this.ListenToTodos().WaitForPostgresChanges();
        this.ShouldTimeOutAfter(this.channel.Subscribe(), ServerDefaultWaitMs + RejectionBackoffMarginMs);
    }

    [TestMethod]
    [DataRow(ShortWaitMs)]
    [DataRow(LongWaitMs)]
    public void Subscribe_ShouldOutlastTheRequestedWait_GivenATimeout(int waitMs)
    {
        this.ListenToTodos().WaitForPostgresChanges(TimeSpan.FromMilliseconds(waitMs));
        this.ShouldTimeOutAfter(this.channel.Subscribe(), waitMs + RejectionBackoffMarginMs);
    }

    [TestMethod]
    public void Subscribe_ShouldKeepALongerTimeout()
    {
        this.ListenToTodos().WaitForPostgresChanges();
        this.ShouldTimeOutAfter(this.channel.Subscribe(LongerSubscribeTimeoutMs), LongerSubscribeTimeoutMs);
    }

    [TestMethod]
    public void Subscribe_ShouldKeepItsTimeout_GivenNoListener()
    {
        this.channel.WaitForPostgresChanges();
        this.ShouldTimeOutAfter(this.channel.Subscribe(), DefaultTimeout);
    }

    [TestMethod]
    [DataRow(0L)]
    [DataRow(-TimeSpan.TicksPerSecond)]
    [DataRow(TimeSpan.TicksPerMillisecond / 2)]
    [DataRow(TimeSpan.TicksPerMillisecond * 3 / 2)]
    public void WaitForPostgresChanges_ShouldThrow_GivenATimeoutThatIsNotAPositiveWholeNumberOfMilliseconds(long ticks) =>
        this.channel.Invoking(channel => channel.WaitForPostgresChanges(TimeSpan.FromTicks(ticks))).Should().Throw<ArgumentException>()
            .WithMessage(NotAPositiveWholeNumberOfMilliseconds, "the server reads the timeout as a positive integer of milliseconds, so the client must not round or truncate it");

    [TestMethod]
    public async Task Subscribe_ShouldThrowTheServersReason_GivenARejectedJoin()
    {
        var reason = $"PostgresChangesSubscribeTimeout: Timed out after {ShortWaitMs}ms waiting for the postgres_changes subscription";
        this.ListenToTodos().WaitForPostgresChanges(TimeSpan.FromMilliseconds(ShortWaitMs));
        var subscribing = this.channel.Subscribe();
        this.socket.Reply(this.channel.Topic, this.channel.JoinPush!.Ref, "error", $$"""{"reason":"{{reason}}"}""");
        var exception = (await subscribing.Awaiting(join => join).Should().ThrowWithinAsync<RealtimeException>(Patience)).Which;
        using (new AssertionScope())
        {
            exception.Reason.Should().Be(FailureHint.Reason.ChannelJoinFailure, "a join the server rejects fails Subscribe");
            exception.Message.Should().Contain(reason, "the caller needs the server's reason to tell why the listeners never streamed");
        }
    }

    private RealtimeChannel ListenToTodos()
    {
        this.channel.OnPostgresChange((_, _) => { }, ListenType.Inserts, new PostgresChangesFilter { Table = "todos" });
        return this.channel;
    }

    private void ShouldTimeOutAfter(Task subscribing, int timeoutMs)
    {
        this.clock.Advance(TimeSpan.FromMilliseconds(timeoutMs - 1));
        subscribing.IsCompleted.Should().BeFalse("the join has a millisecond left");
        this.clock.Advance(TimeSpan.FromMilliseconds(1));
        subscribing.Exception!.InnerException.Should().BeOfType<RealtimeException>()
            .Which.Reason.Should().Be(FailureHint.Reason.PushTimeout, "a join nobody answers in time fails Subscribe instead of hanging");
    }
}
