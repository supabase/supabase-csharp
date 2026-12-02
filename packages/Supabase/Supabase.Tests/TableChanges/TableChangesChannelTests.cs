using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;
using Supabase.Realtime;
using Supabase.Realtime.Interfaces;
using Supabase.Tests.Models;
using static Supabase.Realtime.PostgresChanges.PostgresChangesOptions;

namespace Supabase.Tests.TableChanges;

/// <summary>
///     The channel a table opens to listen to its changes: <c>realtime:{schema}:{table}</c> in the schema the table's
///     requests target, unless the table was built with a schema of its own.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class TableChangesChannelTests
{
    private const string RestUrl = "http://localhost/rest/v1";

    [Table("users")]
    private sealed class PlainUser : BaseModel
    {
        [PrimaryKey("username", true)] public string? Username { get; set; }
    }

    private readonly IRealtimeClient<RealtimeSocket, RealtimeChannel> realtime =
        Substitute.For<IRealtimeClient<RealtimeSocket, RealtimeChannel>>();

    [TestInitialize]
    public void StopAtTheChannel() =>
        this.realtime.Channel(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(),
                Arg.Any<string?>(), Arg.Any<Dictionary<string, string>?>())
            .Returns(_ => throw new OperationCanceledException());

    private async Task Listen<TModel>(SupabaseTable<TModel> table) where TModel : BaseModel, new() =>
        await table.Invoking(changes => changes.On(ListenType.Inserts, (_, _) => { }))
            .Should().ThrowAsync<OperationCanceledException>();

    private void ShouldHaveOpened(string schema, string table) =>
        this.realtime.Received(1).Channel("realtime", schema, table, Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Any<Dictionary<string, string>?>());

    [TestMethod]
    public async Task On_ShouldListenInTheSchemaOfTheTable()
    {
        await this.Listen(new SupabaseTable<PersonalUser>(new Postgrest.Client(RestUrl), this.realtime));
        this.ShouldHaveOpened("personal", "users");
    }

    [TestMethod]
    public async Task On_ShouldListenInTheDerivedSchema_GivenAClientDerivedWithWithSchema()
    {
        await this.Listen(new SupabaseTable<PersonalUser>(new Postgrest.Client(RestUrl).WithSchema("archive"), this.realtime));
        this.ShouldHaveOpened("archive", "users");
    }

    [TestMethod]
    public async Task On_ShouldListenInTheClientSchema_GivenATableWithoutASchema()
    {
        var client = new Postgrest.Client(RestUrl, new Postgrest.ClientOptions { Schema = "archive" });
        await this.Listen(new SupabaseTable<PlainUser>(client, this.realtime));
        this.ShouldHaveOpened("archive", "users");
    }

    [TestMethod]
    public async Task On_ShouldListenInTheGivenSchema_GivenAnExplicitSchema()
    {
        await this.Listen(new SupabaseTable<PersonalUser>(new Postgrest.Client(RestUrl), this.realtime, "audit"));
        this.ShouldHaveOpened("audit", "users");
    }

    [TestMethod]
    public void From_ShouldBuildATableInItsOwnSchema() =>
        new Client("http://localhost", "key", new SupabaseOptions { AutoConnectRealtime = false })
            .From<PersonalUser>().Schema.Should().Be("personal");

    [TestMethod]
    public void StatelessFrom_ShouldBuildATableInItsOwnSchema() =>
        StatelessClient.From<PersonalUser>("http://localhost", "key").Schema.Should().Be("personal");
}
