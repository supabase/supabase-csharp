using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Realtime;
using Supabase.Realtime.Channel;
using Supabase.Realtime.Exceptions;
using Supabase.Realtime.Interfaces;
using Supabase.Tests.Models;
using static Supabase.Realtime.Constants;
using static Supabase.Realtime.PostgresChanges.PostgresChangesOptions;

namespace Supabase.Tests.TableChanges;

/// <summary>
///     Listening to a table's changes: the table connects the realtime client when it has no connected socket,
///     then subscribes the channel it opened. The channel is already subscribed, so no server is involved.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class TableChangesSubscribeTests
{
    private const string RealtimeUrl = "ws://127.0.0.1:54321/realtime/v1";

    private static RealtimeChannel SubscribedChannel(IRealtimeSocket socket) =>
        new(socket, "realtime:personal:users",
            new ChannelOptions(new ClientOptions(), () => null, new JsonSerializerOptions()))
        { IsSubscribed = true };

    private static SupabaseTable<PersonalUser> Table(FakeRealtimeClient realtime) =>
        new(new Postgrest.Client("http://localhost/rest/v1"), realtime);

    [TestMethod]
    public async Task On_ShouldConnectTheClientAndReturnTheChannel_GivenADisconnectedSocket()
    {
        var socket = new RealtimeSocket(RealtimeUrl, new ClientOptions());
        var realtime = new FakeRealtimeClient(socket, SubscribedChannel(socket));
        var result = await Table(realtime).On(ListenType.Inserts, (_, _) => { });
        result.Should().BeSameAs(realtime.OpenedChannel);
        realtime.Connects.Should().Be(1, "a table cannot listen before the realtime client is connected");
    }

    [TestMethod]
    public async Task On_ShouldConnectTheClient_GivenNoSocketYet()
    {
        var realtime = new FakeRealtimeClient(null, SubscribedChannel(new RealtimeSocket(RealtimeUrl, new ClientOptions())));
        await Table(realtime).On(ListenType.Inserts, (_, _) => { });
        realtime.Connects.Should().Be(1);
    }

    private sealed class FakeRealtimeClient(IRealtimeSocket? socket, RealtimeChannel channel)
        : IRealtimeClient<RealtimeSocket, RealtimeChannel>
    {
        public RealtimeChannel OpenedChannel => channel;
        public int Connects { get; private set; }
        public Func<Dictionary<string, string>>? GetHeaders { get; set; }
        public ClientOptions Options => new();
        public JsonSerializerOptions SerializerSettings => new();
        public IRealtimeSocket? Socket => socket;
        public ConnectionState ConnectionState => ConnectionState.Closed;
        public ReadOnlyDictionary<string, RealtimeChannel> Subscriptions => throw new NotSupportedException();
        public RealtimeChannel Channel(string channelName) => channel;
        public RealtimeChannel PrivateChannel(string channelName) => channel;
        public RealtimeChannel Channel(string channelName, ChannelOptions options) => channel;

        public RealtimeChannel Channel(string database = "realtime", string schema = "public", string table = "*",
            string? column = null, string? value = null, Dictionary<string, string>? parameters = null) => channel;

        public Task<IRealtimeClient<RealtimeSocket, RealtimeChannel>> ConnectAsync()
        {
            this.Connects++;
            return Task.FromResult<IRealtimeClient<RealtimeSocket, RealtimeChannel>>(this);
        }

        public void AddStateChangedHandler(IRealtimeClient<RealtimeSocket, RealtimeChannel>.SocketStateEventHandler handler) => throw new NotSupportedException();
        public void RemoveStateChangedHandler(IRealtimeClient<RealtimeSocket, RealtimeChannel>.SocketStateEventHandler handler) => throw new NotSupportedException();
        public void ClearStateChangedHandlers() => throw new NotSupportedException();
        public void AddHeartbeatHandler(IRealtimeClient<RealtimeSocket, RealtimeChannel>.HeartbeatEventHandler handler) => throw new NotSupportedException();
        public void RemoveHeartbeatHandler(IRealtimeClient<RealtimeSocket, RealtimeChannel>.HeartbeatEventHandler handler) => throw new NotSupportedException();
        public void ClearHeartbeatHandlers() => throw new NotSupportedException();
        public void ProbeConnection() => throw new NotSupportedException();
        public void AddDebugHandler(IRealtimeDebugger.DebugEventHandler handler) => throw new NotSupportedException();
        public void RemoveDebugHandler(IRealtimeDebugger.DebugEventHandler handler) => throw new NotSupportedException();
        public void ClearDebugHandlers() => throw new NotSupportedException();

        public IRealtimeClient<RealtimeSocket, RealtimeChannel> Connect(
            Action<IRealtimeClient<RealtimeSocket, RealtimeChannel>, RealtimeException?>? callback = null) => throw new NotSupportedException();

        public IRealtimeClient<RealtimeSocket, RealtimeChannel> Disconnect(WebSocketCloseStatus code = WebSocketCloseStatus.NormalClosure,
            string reason = "Programmatic Disconnect") => throw new NotSupportedException();

        public void Remove(RealtimeChannel channel) => throw new NotSupportedException();
        public void RemoveAll() => throw new NotSupportedException();
        public void SetAuth(string jwt) => throw new NotSupportedException();
    }
}
