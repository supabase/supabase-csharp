using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using Supabase.Postgrest.Interfaces;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.Filtering;

/// <summary>
///     Filter values rendered under a culture with a decimal comma and day-first dates: the query string carries
///     the culture-invariant form PostgREST parses, whatever the caller's culture.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class FilterCultureTests
{
    private readonly Client client = new("http://localhost:54321/rest/v1");
    private CultureInfo? callerCulture;

    [TestInitialize]
    public void UseGermanCulture()
    {
        this.callerCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
    }

    [TestCleanup]
    public void RestoreCulture() => CultureInfo.CurrentCulture = this.callerCulture!;

    private static string Parameter<TModel>(IPostgrestTable<TModel> table, string name) where TModel : Supabase.Postgrest.Models.BaseModel, new() =>
        HttpUtility.ParseQueryString(new Uri(table.GenerateUrl()).Query)[name]!;

    [TestMethod]
    public void Filter_ShouldRenderADecimalPoint_GivenAFloat() =>
        Parameter(this.client.Table<KitchenSink>().Filter("float_value", Operator.Equals, 1.5f), "float_value")
            .Should().Be("eq.1.5", "PostgREST parses numbers with a decimal point");

    [TestMethod]
    public void Where_ShouldRenderADecimalPoint_GivenADouble() =>
        Parameter(this.client.Table<KitchenSink>().Where(row => row.DoubleValue > 1.5), "double_value")
            .Should().Be("gt.1.5", "PostgREST parses numbers with a decimal point");

    [TestMethod]
    public void Where_ShouldRenderTheIsoDate_GivenADateOnly()
    {
        var day = new DateOnly(2024, 2, 1);
        Parameter(this.client.Table<DatedRow>().Where(row => row.Day == day), "day")
            .Should().Be("eq.2024-02-01", "an ISO date reads the same under every DateStyle");
    }

    [TestMethod]
    public void Filter_ShouldRenderEachItemInIsoForm_GivenInWithDateOnlyAndTimeOnly() =>
        Parameter(this.client.Table<KitchenSink>().Filter("string_value", Operator.In,
                new List<object> { new DateOnly(2024, 2, 1), new TimeOnly(9, 5, 7) }), "string_value")
            .Should().Be("in.(\"2024-02-01\",\"09:05:07\")");

    [TestMethod]
    public void Filter_ShouldRenderEachItemInvariantly_GivenInWithDoubles() =>
        Parameter(this.client.Table<KitchenSink>().Filter("double_value", Operator.In, new List<double> { 1.5, 2.5 }),
            "double_value").Should().Be("in.(\"1.5\",\"2.5\")");

    [TestMethod]
    public void Filter_ShouldRenderEachItemInRoundTripFormat_GivenInWithDateTimes() =>
        Parameter(this.client.Table<KitchenSink>().Filter("datetime_value", Operator.In,
                new List<DateTime> { new(2024, 2, 1, 12, 0, 0) }), "datetime_value")
            .Should().Be("in.(\"2024-02-01T12:00:00.0000000\")");

    [TestMethod]
    public void Filter_ShouldRenderEachItemInRoundTripFormat_GivenInWithDateTimeOffsets() =>
        Parameter(this.client.Table<KitchenSink>().Filter("datetime_value", Operator.In,
                new List<DateTimeOffset> { new(2024, 2, 1, 12, 0, 0, TimeSpan.FromHours(5)) }), "datetime_value")
            .Should().Be("in.(\"2024-02-01T12:00:00.0000000+05:00\")");

    [TestMethod]
    public void Filter_ShouldRenderEachItemInvariantly_GivenContainsWithFloats() =>
        Parameter(this.client.Table<KitchenSink>().Filter("list_of_floats", Operator.Contains, new List<float> { 1.5f }),
            "list_of_floats").Should().Be("cs.{1.5}");

    [TestMethod]
    public void Filter_ShouldRenderEachPatternInvariantly_GivenLikeAnyWithANumber() =>
        Parameter(this.client.Table<KitchenSink>().Filter("string_value", Operator.LikeAny, new List<object> { 1.5 }),
            "string_value").Should().Be("like(any).{\"1.5\"}");
}
