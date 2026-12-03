using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.WriteRowValues;

/// <summary>
///     Writing rows from values that set only some columns, against a live PostgREST on <c>kitchen_sink</c>, whose
///     <c>bool_value</c> defaults to <c>false</c>. Each test writes rows tagged with its own marker and removes them.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class RowValuesTests
{
    private readonly string marker = $"values-{Guid.NewGuid():N}";
    private readonly List<Guid> written = new();

    [TestCleanup]
    public async Task RemoveTheWrittenRows()
    {
        await LocalStack.Client().Table<SinkRow>().Filter("string_value", Operator.Like, $"{this.marker}%").Delete();
        foreach (var id in this.written)
            await LocalStack.Client().Table<SinkRow>().Filter("id", Operator.Equals, id.ToString()).Delete();
    }

    private static SinkValues Values(params (string Column, object? Value)[] columns) =>
        new(columns.ToDictionary(column => column.Column, column => column.Value));

    private async Task<SinkRow> Read(string stringValue) =>
        (await LocalStack.Client().Table<SinkRow>().Filter("string_value", Operator.Equals, stringValue).Single())!;

    [TestMethod]
    public async Task InsertAsync_ShouldApplyTheDefault_GivenAColumnLeftOut()
    {
        await LocalStack.Client().Table<SinkRow>().InsertAsync(Values(("string_value", this.marker)));
        (await this.Read(this.marker)).BoolValue.Should().BeFalse("bool_value defaults to false");
    }

    [TestMethod]
    public async Task InsertAsync_ShouldWriteNull_GivenANullValue()
    {
        await LocalStack.Client().Table<SinkRow>().InsertAsync(Values(("string_value", this.marker), ("bool_value", null)));
        (await this.Read(this.marker)).BoolValue.Should().BeNull();
    }

    [TestMethod]
    public async Task InsertManyAsync_ShouldApplyTheDefaultPerRow_GivenRowsThatSetDifferentColumns()
    {
        await LocalStack.Client().Table<SinkRow>().InsertManyAsync(new[]
        {
            Values(("string_value", $"{this.marker}-a")),
            Values(("string_value", $"{this.marker}-b"), ("bool_value", true))
        });
        using var scope = new AssertionScope();
        (await this.Read($"{this.marker}-a")).BoolValue.Should().BeFalse("a column a row leaves out takes its default, not null");
        (await this.Read($"{this.marker}-b")).BoolValue.Should().BeTrue();
    }

    [TestMethod]
    public async Task InsertManyAsync_ShouldInsertRowsOfDefaults_GivenRowsThatSetNoColumn()
    {
        var inserted = await LocalStack.Client().Table<SinkRow>().InsertManyAsync(new[] { Values(), Values() });
        this.written.AddRange(inserted.Models.Select(row => row.Id!.Value));
        inserted.Models.Should().HaveCount(2).And.OnlyContain(row => row.BoolValue == false);
    }

    [TestMethod]
    public async Task UpsertAsync_ShouldUpdateTheRow_GivenAnExistingPrimaryKey()
    {
        var id = (await LocalStack.Client().Table<SinkRow>().InsertAsync(Values(("string_value", this.marker)))).Model!.Id!.Value;
        await LocalStack.Client().Table<SinkRow>().UpsertAsync(Values(("id", id), ("string_value", $"{this.marker}-upserted")));
        (await this.Read($"{this.marker}-upserted")).Id.Should().Be(id);
    }

    [TestMethod]
    public async Task UpdateAsync_ShouldChangeOnlyTheColumnsItSets()
    {
        await LocalStack.Client().Table<SinkRow>().InsertAsync(Values(("string_value", this.marker), ("bool_value", true)));
        await LocalStack.Client().Table<SinkRow>().Filter("string_value", Operator.Equals, this.marker)
            .UpdateAsync(Values(("string_value", $"{this.marker}-updated")));
        (await this.Read($"{this.marker}-updated")).BoolValue.Should().BeTrue("a column the update leaves out keeps its value");
    }

    [TestMethod]
    public async Task UpdateAsync_ShouldChangeNothingAndReturnNoRow_GivenNoColumn()
    {
        await LocalStack.Client().Table<SinkRow>().InsertAsync(Values(("string_value", this.marker), ("bool_value", true)));
        var updated = await LocalStack.Client().Table<SinkRow>().Filter("string_value", Operator.Equals, this.marker)
            .UpdateAsync(Values());
        using var scope = new AssertionScope();
        updated.Models.Should().BeEmpty("PostgREST answers an update that sets no column with no row, even when the filter matches");
        (await this.Read(this.marker)).BoolValue.Should().BeTrue();
    }
}
