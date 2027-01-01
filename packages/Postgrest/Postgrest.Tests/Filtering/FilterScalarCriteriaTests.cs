using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.Filtering;

/// <summary>
///     Scalar criteria the generic <c>Filter</c> takes beyond strings, integers and dates, rendered as LINQ
///     <c>Where</c> renders them, under the invariant culture.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class FilterScalarCriteriaTests
{
    private readonly Client client = new("http://localhost:54321/rest/v1");
    private CultureInfo? callerCulture;

    [TestInitialize]
    public void UseInvariantCulture()
    {
        this.callerCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    }

    [TestCleanup]
    public void RestoreCulture() => CultureInfo.CurrentCulture = this.callerCulture!;

    private static string Parameter<TModel>(IPostgrestTable<TModel> table, string name)
        where TModel : BaseModel, new() =>
        HttpUtility.ParseQueryString(new Uri(table.GenerateUrl()).Query)[name]!;

    [TestMethod]
    public void Filter_ShouldRenderADouble() =>
        Parameter(this.client.Table<KitchenSink>().Filter("double_value", Operator.Equals, 1.5d), "double_value")
            .Should().Be("eq.1.5");

    [TestMethod]
    public void Filter_ShouldRenderADecimal() =>
        Parameter(this.client.Table<KitchenSink>().Filter("double_value", Operator.GreaterThan, 2.25m), "double_value")
            .Should().Be("gt.2.25");

    [TestMethod]
    public void Filter_ShouldRenderATimeSpan() =>
        Parameter(this.client.Table<KitchenSink>().Filter("time_value", Operator.Equals, new TimeSpan(12, 30, 15)),
            "time_value").Should().Be("eq.12:30:15");

    [TestMethod]
    public void Filter_ShouldRenderADateOnly() =>
        Parameter(this.client.Table<KitchenSink>().Filter("date_value", Operator.Equals, new DateOnly(2024, 2, 1)),
            "date_value").Should().Be("eq.2024-02-01", "a DateOnly is sent in the ISO form System.Text.Json writes");

    [TestMethod]
    [DataRow(12, 30, 15, 0, "eq.12:30:15")]
    [DataRow(12, 30, 0, 500, "eq.12:30:00.5")]
    public void Filter_ShouldRenderATimeOnlyWithItsSeconds(int hour, int minute, int second, int millisecond, string expected) =>
        Parameter(this.client.Table<KitchenSink>().Filter("time_value", Operator.Equals,
            new TimeOnly(hour, minute, second, millisecond)), "time_value").Should().Be(expected,
            "a TimeOnly is sent in the ISO form System.Text.Json writes, seconds included");

    [TestMethod]
    public void Filter_ShouldRenderAGuid() =>
        Parameter(this.client.Table<KitchenSink>().Filter("uuidv4", Operator.Equals,
            new Guid("d4760e68-278b-4f2d-b645-ccb40be5c407")), "uuidv4").Should().Be("eq.d4760e68-278b-4f2d-b645-ccb40be5c407");

    [TestMethod]
    public void Filter_ShouldRenderTheEnumName_GivenAnEnum() =>
        Parameter(this.client.Table<KitchenSink>().Filter("string_value", Operator.Equals, DayOfWeek.Friday),
            "string_value").Should().Be("eq.Friday");

    [TestMethod]
    public void Filter_ShouldRenderTheEnumMemberValue_GivenAMappedEnum() =>
        Parameter(this.client.Table<KitchenSink>().Filter("string_value", Operator.Equals, Todo.TodoStatus.IN_PROGRESS),
            "string_value").Should().Be("eq.IN PROGRESS");

    [TestMethod]
    public void Where_ShouldRenderTheEnumMemberValue_GivenAMappedEnum() =>
        Parameter(this.client.Table<Todo>().Where(todo => todo.Status == Todo.TodoStatus.IN_PROGRESS), "status")
            .Should().Be("eq.IN PROGRESS");

    [TestMethod]
    public void Where_ShouldRenderTheEnumMemberValues_GivenACapturedList()
    {
        var statuses = new List<Todo.TodoStatus> { Todo.TodoStatus.NOT_STARTED, Todo.TodoStatus.DONE };

        Parameter(this.client.Table<Todo>().Where(todo => statuses.Contains(todo.Status)), "status")
            .Should().Be("in.(\"NOT STARTED\",\"DONE\")");
    }

    [TestMethod]
    public void Where_ShouldRenderTheEnumName_GivenAMemberAndEnumsAsStrings()
    {
        var strings = new Client("http://localhost:54321/rest/v1", new ClientOptions { SerializeEnumsAsStrings = true });

        Parameter(strings.Table<Todo>().Where(todo => todo.UserId == 1 && todo.Status != Todo.TodoStatus.DONE), "and")
            .Should().Be("(user_id.eq.1,status.neq.DONE)");
        Parameter(strings.Table<KitchenSink>().Where(sink => sink.IntValue == 1), "int_value").Should().Be("eq.1");
    }

    [TestMethod]
    public void Where_ShouldKeepTheNumber_GivenAnEnumWrittenAsANumber() =>
        Parameter(this.client.Table<EnumRow>().Where(row => row.Day == DayOfWeek.Friday), "day").Should().Be("eq.5");

    [TestMethod]
    public void Where_ShouldRenderTheEnumMemberValue_GivenANullableColumn() =>
        Parameter(this.client.Table<EnumRow>().Where(row => row.Status == Todo.TodoStatus.IN_PROGRESS), "status")
            .Should().Be("eq.IN PROGRESS");

    [TestMethod]
    public void Where_ShouldRenderTheEnumMemberValue_GivenANullableColumnComparedWithItsNumber() =>
        Parameter(this.client.Table<EnumRow>().Where(row => (int) row.Status! == 1), "status")
            .Should().Be("eq.IN PROGRESS");

    [TestMethod]
    public void Where_ShouldRenderIsNull_GivenANullEnumLiteral() =>
        Parameter(this.client.Table<EnumRow>().Where(row => row.Status == null), "status").Should().Be("is.null");

    [Table("enum_rows")]
    private class EnumRow : BaseModel
    {
        [Column("day")] public DayOfWeek Day { get; set; }

        [Column("status")] public Todo.TodoStatus? Status { get; set; }
    }

    [TestMethod]
    public void Filter_ShouldRenderABoolean() =>
        Parameter(this.client.Table<KitchenSink>().Filter("bool_value", Operator.Equals, true), "bool_value")
            .Should().Be("eq.True");
}
