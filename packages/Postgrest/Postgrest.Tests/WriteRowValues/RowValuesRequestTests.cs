using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Support;
using Supabase.Postgrest;
using Supabase.Postgrest.WriteRowValues;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.WriteRowValues;

/// <summary>
///     The request a write from row values sends: exactly the columns the values set, the union of the columns of
///     several rows with their missing columns taking the database default, and the checks made before any request.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class RowValuesRequestTests : RequestApprovalFixture
{
    private static SinkValues Values(params (string Column, object? Value)[] columns) =>
        new(columns.ToDictionary(column => column.Column, column => column.Value));

    [TestMethod]
    public async Task InsertAsync_ShouldPostExactlyTheColumnsTheValuesSet()
    {
        await this.Client.Table<SinkRow>().InsertAsync(Values(("string_value", "a"), ("bool_value", null)));
        using var scope = new AssertionScope();
        this.EmittedRequestMethod.Should().Be("POST");
        this.EmittedRequestBody.Should().Be("""{"string_value":"a","bool_value":null}""");
        this.EmittedRequestQuery.AllKeys.Should().NotContain("columns");
        this.EmittedRequestHeader("Prefer").Should().Be("return=representation");
    }

    [TestMethod]
    public async Task InsertAsync_ShouldApplyTheGivenOptions()
    {
        await this.Client.Table<SinkRow>().InsertAsync(Values(("string_value", "a")),
            new QueryOptions { Returning = QueryOptions.ReturnType.Minimal });
        this.EmittedRequestHeader("Prefer").Should().Be("return=minimal");
    }

    [TestMethod]
    public async Task InsertAsync_ShouldPostAnEmptyObject_GivenValuesThatSetNoColumn()
    {
        await this.Client.Table<SinkRow>().InsertAsync(Values());
        this.EmittedRequestBody.Should().Be("{}", "PostgREST rejects a write without a body (PGRST102)");
    }

    [TestMethod]
    public async Task InsertAsync_ShouldConvertTheValuesLikeAModel()
    {
        await this.Client.Table<SinkRow>().InsertAsync(Values(("datetime_value", new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc))));
        this.EmittedRequestBody.Should().Be("""{"datetime_value":"2026-01-02T03:04:05Z"}""");
    }

    [TestMethod]
    public async Task InsertAsync_ShouldNotUpsert_GivenOptionsThatAskForAnUpsert()
    {
        await this.Client.Table<SinkRow>().InsertAsync(Values(("string_value", "a")), new QueryOptions { Upsert = true });
        this.EmittedRequestHeader("Prefer").Should().NotContain("resolution", "upserts go through UpsertAsync");
    }

    [TestMethod]
    public async Task InsertManyAsync_ShouldSendTheUnionOfTheColumnsAndTheirDefaults_GivenSeveralRows()
    {
        await this.Client.Table<SinkRow>().InsertManyAsync(new[]
        {
            Values(("string_value", "a")),
            Values(("bool_value", true), ("string_value", "b"))
        }, new QueryOptions { MissingFields = QueryOptions.MissingFieldType.Null });
        using var scope = new AssertionScope();
        this.EmittedRequestBody.Should().Be("""[{"string_value":"a"},{"bool_value":true,"string_value":"b"}]""");
        this.EmittedRequestQuery["columns"].Should().Be("\"string_value\",\"bool_value\"");
        this.EmittedRequestHeader("Prefer").Should().Be("return=representation,missing=default",
            "a column a row leaves out takes its default, whatever the options say");
    }

    [TestMethod]
    public async Task InsertManyAsync_ShouldSendNoColumns_GivenRowsThatSetNoColumn()
    {
        await this.Client.Table<SinkRow>().InsertManyAsync(new[] { Values(), Values() });
        using var scope = new AssertionScope();
        this.EmittedRequestBody.Should().Be("[{},{}]");
        this.EmittedRequestQuery.AllKeys.Should().NotContain("columns");
    }

    [TestMethod]
    public async Task UpsertAsync_ShouldMergeDuplicatesOnTheGivenConflict()
    {
        await this.Client.Table<SinkRow>().UpsertAsync(Values(("id", "7"), ("string_value", "a")),
            new QueryOptions { OnConflict = "unique_value" });
        using var scope = new AssertionScope();
        this.EmittedRequestBody.Should().Be("""{"id":"7","string_value":"a"}""");
        this.EmittedRequestHeader("Prefer").Should().Be("resolution=merge-duplicates,return=representation");
        this.EmittedRequestQuery["on_conflict"].Should().Be("unique_value");
    }

    [TestMethod]
    public async Task UpsertManyAsync_ShouldSendTheUnionOfTheColumnsAndTheirDefaults_GivenSeveralRows()
    {
        await this.Client.Table<SinkRow>().UpsertManyAsync(new[] { Values(("id", "1")), Values(("id", "2"), ("string_value", "b")) });
        using var scope = new AssertionScope();
        this.EmittedRequestQuery["columns"].Should().Be("\"id\",\"string_value\"");
        this.EmittedRequestHeader("Prefer").Should().Be("resolution=merge-duplicates,return=representation,missing=default");
    }

    [TestMethod]
    public async Task UpdateAsync_ShouldPatchTheFilteredRowsWithExactlyTheColumnsTheValuesSet()
    {
        await this.Client.Table<SinkRow>().Filter("id", Operator.Equals, "7").UpdateAsync(Values(("string_value", "a")));
        using var scope = new AssertionScope();
        this.EmittedRequestMethod.Should().Be("PATCH");
        this.EmittedRequestBody.Should().Be("""{"string_value":"a"}""");
        this.EmittedRequestQuery["id"].Should().Be("eq.7");
    }

    [TestMethod]
    public async Task UpdateAsync_ShouldApplyTheGivenOptions()
    {
        await this.Client.Table<SinkRow>().Filter("id", Operator.Equals, "7").UpdateAsync(Values(("string_value", "a")),
            new QueryOptions { Count = QueryOptions.CountType.Exact });
        this.EmittedRequestHeader("Prefer").Should().Be("return=representation,count=exact");
    }

    [TestMethod]
    public async Task UpdateAsync_ShouldDropThePendingFilters_GivenALaterRead()
    {
        var table = this.Client.Table<SinkRow>();
        await table.Filter("id", Operator.Equals, "7").UpdateAsync(Values(("string_value", "a")));
        await table.Get();
        this.EmittedRequestQueryOfLast.AllKeys.Should().NotContain("id");
    }

    [TestMethod]
    public async Task UpdateAsync_ShouldPatchWithAnEmptyObject_GivenValuesThatSetNoColumn()
    {
        await this.Client.Table<SinkRow>().Filter("id", Operator.Equals, "7").UpdateAsync(Values());
        this.EmittedRequestBody.Should().Be("{}", "an update that sets no column is the service's to answer");
    }

    [TestMethod]
    public async Task InsertAsync_ShouldThrowBeforeAnyRequest_GivenNoValues()
    {
        await this.Client.Table<SinkRow>().Invoking(table => table.InsertAsync(null!))
            .Should().ThrowAsync<ArgumentNullException>().WithParameterName("values");
        this.EmittedRequestCount.Should().Be(0);
    }

    [TestMethod]
    public Task InsertManyAsync_ShouldThrow_GivenNoRows() =>
        this.Client.Table<SinkRow>().Invoking(table => table.InsertManyAsync(null!))
            .Should().ThrowAsync<ArgumentNullException>().WithParameterName("values");

    [TestMethod]
    public Task InsertManyAsync_ShouldThrow_GivenANullRow() =>
        this.Client.Table<SinkRow>().Invoking(table => table.InsertManyAsync(new IPostgrestInsert<SinkRow>[] { Values(), null! }))
            .Should().ThrowAsync<ArgumentNullException>().WithParameterName("values");

    [TestMethod]
    public Task InsertAsync_ShouldThrow_GivenValuesWithoutColumns() =>
        this.Client.Table<SinkRow>().Invoking(table => table.InsertAsync(new SinkValues(null!)))
            .Should().ThrowAsync<ArgumentNullException>().WithParameterName("values");

    [TestMethod]
    public Task UpdateAsync_ShouldThrow_GivenNoChanges() =>
        this.Client.Table<SinkRow>().Invoking(table => table.UpdateAsync(null!))
            .Should().ThrowAsync<ArgumentNullException>().WithParameterName("changes");
}
