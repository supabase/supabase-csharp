using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Supabase.Functions.Interfaces;
using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;
using Supabase.Realtime;
using Supabase.Realtime.Interfaces;
using Supabase.Storage;
using Supabase.Storage.Interfaces;
using static Supabase.Realtime.PostgresChanges.PostgresChangesOptions;

namespace Supabase.Tests.QueryTableByName;

/// <summary>
///     A table the composed client opens by name: its requests and its Realtime channel target that table, in the
///     schema the model's table would use, and a name that cannot be one path segment is rejected.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class NamedTableTests
{
    private const string RestUrl = "http://localhost/rest/v1";
    private const string Archive = "shelf_items_archive";

    private readonly IRealtimeClient<RealtimeSocket, RealtimeChannel> realtime =
        Substitute.For<IRealtimeClient<RealtimeSocket, RealtimeChannel>>();

    [TestInitialize]
    public void StopAtTheChannel()
    {
        this.realtime.Options.Returns(new Realtime.ClientOptions());
        this.realtime.Channel(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(),
                Arg.Any<string?>(), Arg.Any<Dictionary<string, string>?>())
            .Returns(_ => throw new OperationCanceledException());
    }

    [TestMethod]
    public void From_ShouldTargetTheNamedTable() =>
        this.Client().From<ShelfItem>(Archive).GenerateUrl().Should().Be($"{RestUrl}/{Archive}");

    [TestMethod]
    public async Task On_ShouldListenToTheNamedTable()
    {
        await this.Client().From<ShelfItem>(Archive).Invoking(table => table.On(ListenType.Inserts, (_, _) => { }))
            .Should().ThrowAsync<OperationCanceledException>();
        this.realtime.Received(1).Channel("realtime", "public", Archive, Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Any<Dictionary<string, string>?>());
    }

    [TestMethod]
    public void From_ShouldThrowArgumentException_GivenAnEmptyName() =>
        this.Client().Invoking(client => client.From<ShelfItem>(""))
            .Should().Throw<ArgumentException>().Which.ParamName.Should().Be("tableName");

    private Client Client() =>
        new(Substitute.For<IGotrueClient<User, Session>>(), this.realtime, Substitute.For<IFunctionsClient>(),
            new Postgrest.Client(RestUrl), Substitute.For<IStorageClient<Bucket, FileObject>>(), new SupabaseOptions());
}
