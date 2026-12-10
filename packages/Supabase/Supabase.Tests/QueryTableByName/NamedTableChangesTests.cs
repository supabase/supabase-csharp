using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Realtime;
using static Supabase.Postgrest.Constants;
using static Supabase.Realtime.PostgresChanges.PostgresChangesOptions;

namespace Supabase.Tests.QueryTableByName;

/// <summary>
///     Listening to the changes of a table opened by name through the composed client, against a live Supabase CLI
///     stack whose realtime publication includes <c>shelf_items_archive</c>. The test inserts a row of its own, waits
///     for that insert only, and removes it.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class NamedTableChangesTests
{
    private const string ServiceKey = "sb_secret_N7UND0UgjKTVK-Uodkm0Hg_xSvEMPvz";
    private const string Archive = "shelf_items_archive";
    private static readonly TimeSpan ChangeDeadline = TimeSpan.FromSeconds(15);

    private Client client = null!;
    private RealtimeChannel? channel;
    private readonly string code = $"changes-{Guid.NewGuid():N}";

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
    public async Task RemoveTheRowAndTheChannel()
    {
        if (this.channel != null)
            this.client.Realtime.Remove(this.channel);
        await this.client.From<ShelfItem>(Archive).Filter("code", Operator.Equals, this.code).Delete();
        this.client.Realtime.Disconnect();
    }

    [TestMethod]
    public async Task On_ShouldReceiveAnInsertIntoTheNamedTable() =>
        (await this.ReceiveTheInsert()).Name.Should().Be("archived");

    [TestMethod]
    public async Task Update_ShouldWriteToTheNamedTable_GivenAModelFromAChange()
    {
        var item = await this.ReceiveTheInsert();
        item.Name = "updated";
        await item.Update<ShelfItem>();
        (await this.client.From<ShelfItem>(Archive).Filter("code", Operator.Equals, this.code).Single())!.Name
            .Should().Be("updated", "the model of a change writes back to the table the change happened in");
    }

    private async Task<ShelfItem> ReceiveTheInsert()
    {
        var inserted = new TaskCompletionSource<ShelfItem>(TaskCreationOptions.RunContinuationsAsynchronously);
        this.channel = await this.client.From<ShelfItem>(Archive).On(ListenType.Inserts, (_, change) =>
        {
            if (change.Model<ShelfItem>() is { } item && item.Code == this.code)
                inserted.TrySetResult(item);
        });
        await this.client.From<ShelfItem>(Archive).Insert(new ShelfItem { Code = this.code, Name = "archived" });
        return await inserted.Task.WaitAsync(ChangeDeadline);
    }
}
