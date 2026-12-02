using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Realtime;
using Supabase.Tests.Models;
using static Supabase.Postgrest.Constants;
using static Supabase.Realtime.PostgresChanges.PostgresChangesOptions;

namespace Supabase.Tests.TableChanges;

/// <summary>
///     Listening to the changes of a table outside <c>public</c> through the composed client, against a live
///     Supabase CLI stack whose realtime publication includes <c>personal.users</c>. Each test inserts a user of
///     its own, waits for that insert only, since other runs write to the same table, and removes it.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class TableChangesTests
{
    private const string ServiceKey = "sb_secret_N7UND0UgjKTVK-Uodkm0Hg_xSvEMPvz";
    private static readonly TimeSpan ChangeDeadline = TimeSpan.FromSeconds(15);

    private Client client = null!;
    private RealtimeChannel? channel;
    private readonly string username = $"changes-{Guid.NewGuid():N}";

    [TestInitialize]
    public async Task InitializeClient()
    {
        this.client = new Client("http://localhost", ServiceKey, new SupabaseOptions
        {
            AuthUrlFormat = "{0}:54321/auth/v1",
            RealtimeUrlFormat = "ws://127.0.0.1:54321/realtime/v1",
            RestUrlFormat = "{0}:54321/rest/v1",
            AutoConnectRealtime = false
        });
        await this.client.InitializeAsync();
    }

    [TestCleanup]
    public async Task RemoveTheUserAndTheChannel()
    {
        if (this.channel != null)
            this.client.Realtime.Remove(this.channel);
        await this.client.From<PersonalUser>().Filter("username", Operator.Equals, this.username).Delete();
        this.client.Realtime.Disconnect();
    }

    [TestMethod]
    public async Task On_ShouldReceiveAnInsert_GivenATableInAnotherSchema()
    {
        var inserted = new TaskCompletionSource<PersonalUser>(TaskCreationOptions.RunContinuationsAsynchronously);
        this.channel = await this.client.From<PersonalUser>().On(ListenType.Inserts, (_, change) =>
        {
            if (change.Model<PersonalUser>() is { } user && user.Username == this.username)
                inserted.TrySetResult(user);
        });
        await this.client.From<PersonalUser>().Insert(new PersonalUser { Username = this.username, Status = "ONLINE" });
        (await inserted.Task.WaitAsync(ChangeDeadline)).Status.Should().Be("ONLINE");
    }
}
