using System;
using System.Net;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Support;
using Supabase.Postgrest.Exceptions;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.QueryTableByName;

/// <summary>
///     A table opened by name against the local stack: <c>shelf_items_archive</c> has the shape of
///     <c>shelf_items</c>, the table <see cref="ShelfItem" /> maps. Each test writes a row with a code of its own to
///     both tables and removes them, so reads, writes and model writes can show which table they reached.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class NamedTableTests
{
    private const string Archive = "shelf_items_archive";
    private const string ArchivedName = "archived";
    private const string ShelvedName = "shelved";

    private string code = null!;

    [TestInitialize]
    public async Task InsertTheSameCodeInBothTables()
    {
        this.code = $"named-{Guid.NewGuid():N}";
        await LocalStack.Client().Table<ShelfItem>().Insert(new ShelfItem { Code = this.code, Name = ShelvedName });
        await LocalStack.Client().From<ShelfItem>(Archive).Insert(new ShelfItem { Code = this.code, Name = ArchivedName });
    }

    [TestCleanup]
    public async Task DeleteBothRows()
    {
        await LocalStack.Client().Table<ShelfItem>().Filter("code", Operator.Equals, this.code).Delete();
        await LocalStack.Client().From<ShelfItem>(Archive).Filter("code", Operator.Equals, this.code).Delete();
    }

    [TestMethod]
    public async Task Get_ShouldReadTheNamedTable() =>
        (await this.ReadArchived())!.Name.Should().Be(ArchivedName, "the query targets the table it was opened by");

    [TestMethod]
    public async Task Update_ShouldWriteToTheNamedTable_GivenAModelReadFromIt()
    {
        var item = await this.ReadArchived();
        item!.Price = "9.99";
        await item.Update<ShelfItem>();
        (await this.ReadArchived())!.Price.Should().Be("9.99", "a model read by name writes back to the table it was read from");
    }

    [TestMethod]
    public async Task Update_ShouldLeaveTheModelTable_GivenAModelReadByName()
    {
        var item = await this.ReadArchived();
        item!.Price = "9.99";
        await item.Update<ShelfItem>();
        (await this.ReadShelved())!.Price.Should().BeNull("the row with the same code in the [Table] table is not the model's row");
    }

    [TestMethod]
    public async Task Delete_ShouldRemoveTheRowOfTheNamedTable_GivenAModelReadFromIt()
    {
        await (await this.ReadArchived())!.Delete<ShelfItem>();
        (await this.ReadArchived()).Should().BeNull("a model read by name deletes its row in the table it was read from");
    }

    [TestMethod]
    public async Task Delete_ShouldLeaveTheModelTable_GivenAModelReadByName()
    {
        await (await this.ReadArchived())!.Delete<ShelfItem>();
        (await this.ReadShelved()).Should().NotBeNull("the row with the same code in the [Table] table is not the model's row");
    }

    [TestMethod]
    public async Task Get_ShouldThrowUndefinedTable_GivenNoTableHasTheName()
    {
        var act = () => LocalStack.Client().From<ShelfItem>("no_such_table").Get();
        var failure = (await act.Should().ThrowAsync<PostgrestException>()).Which;
        failure.StatusCode.Should().Be((int) HttpStatusCode.NotFound);
        failure.Reason.Should().Be(FailureHint.Reason.UndefinedTable, "PostgREST answers a relation missing from its schema cache with PGRST205");
    }

    private Task<ShelfItem?> ReadArchived() =>
        LocalStack.Client().From<ShelfItem>(Archive).Filter("code", Operator.Equals, this.code).Single();

    private Task<ShelfItem?> ReadShelved() =>
        LocalStack.Client().Table<ShelfItem>().Filter("code", Operator.Equals, this.code).Single();
}
