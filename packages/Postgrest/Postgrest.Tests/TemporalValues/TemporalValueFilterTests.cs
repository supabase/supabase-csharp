using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest;
using Supabase.Postgrest.Interfaces;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.TemporalValues;

/// <summary>
///     Which rows <c>Filter</c>, <c>Not</c> and <c>Or</c> select on each Postgres date and time column, for every
///     <see cref="DateTimeKind" /> and for a <see cref="DateTimeOffset" /> with a non-zero offset (issue #339). Each
///     test seeds a second before, at, and a second after noon on 2024-01-01 under its own label.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class TemporalValueFilterTests
{
    private static readonly DateTime Noon = new(2024, 1, 1, 12, 0, 0);
    private static readonly DateTime NoonUtc = DateTime.SpecifyKind(Noon, DateTimeKind.Utc);

    private readonly string label = Guid.NewGuid().ToString();

    private async Task SeedAroundNoon() =>
        await LocalStack.Client().Table<TemporalValue>().Insert(new[] { -1, 0, 1 }.Select(seconds => new TemporalValue
        {
            Label = this.label,
            TimestampValue = Noon.AddSeconds(seconds),
            TimestamptzValue = NoonUtc.AddSeconds(seconds),
            DateValue = Noon.Date.AddDays(seconds),
            TimeValue = Noon.TimeOfDay.Add(TimeSpan.FromSeconds(seconds))
        }).ToList());

    private IPostgrestTable<TemporalValue> Seeded() =>
        LocalStack.Client().Table<TemporalValue>().Filter("label", Operator.Equals, this.label);

    private static async Task<IEnumerable<int>> SecondsFromNoon(IPostgrestTable<TemporalValue> query) =>
        (await query.Get()).Models.Select(row => (int) (row.TimestampValue!.Value - Noon).TotalSeconds);

    private static DateTime NoonAs(DateTimeKind kind) => DateTime.SpecifyKind(Noon, kind);

    [TestMethod]
    [DataRow(DateTimeKind.Utc)]
    [DataRow(DateTimeKind.Local)]
    [DataRow(DateTimeKind.Unspecified)]
    public async Task FilterTimestamp_ShouldCompareTheWallClock_GivenAnyKind(DateTimeKind kind)
    {
        await this.SeedAroundNoon();
        (await SecondsFromNoon(this.Seeded().Filter("timestamp_value", Operator.GreaterThanOrEqual, NoonAs(kind))))
            .Should().BeEquivalentTo(new[] { 0, 1 });
    }

    [TestMethod]
    public async Task FilterTimestamp_ShouldIgnoreTheOffset_GivenADateTimeOffset()
    {
        await this.SeedAroundNoon();
        (await SecondsFromNoon(this.Seeded().Filter("timestamp_value", Operator.LessThan,
            new DateTimeOffset(Noon, TimeSpan.FromHours(5))))).Should().BeEquivalentTo(new[] { -1 });
    }

    [TestMethod]
    [DataRow(DateTimeKind.Utc)]
    [DataRow(DateTimeKind.Local)]
    public async Task FilterTimestamptz_ShouldCompareTheInstant_GivenAKindWithAnOffset(DateTimeKind kind)
    {
        await this.SeedAroundNoon();
        var noonInKind = kind == DateTimeKind.Local ? NoonUtc.ToLocalTime() : NoonUtc;
        (await SecondsFromNoon(this.Seeded().Filter("timestamptz_value", Operator.Equals, noonInKind)))
            .Should().BeEquivalentTo(new[] { 0 });
    }

    [TestMethod]
    public async Task FilterTimestamptz_ShouldReadTheCriterionAsUtc_GivenAnUnspecifiedKind()
    {
        await this.SeedAroundNoon();
        (await SecondsFromNoon(this.Seeded().Filter("timestamptz_value", Operator.Equals, Noon)))
            .Should().BeEquivalentTo(new[] { 0 });
    }

    [TestMethod]
    public async Task FilterTimestamptz_ShouldCompareTheInstant_GivenADateTimeOffset()
    {
        await this.SeedAroundNoon();
        (await SecondsFromNoon(this.Seeded().Filter("timestamptz_value", Operator.GreaterThan,
            new DateTimeOffset(2024, 1, 1, 17, 0, 0, TimeSpan.FromHours(5))))).Should().BeEquivalentTo(new[] { 1 });
    }

    [TestMethod]
    [DataRow(DateTimeKind.Utc)]
    [DataRow(DateTimeKind.Local)]
    [DataRow(DateTimeKind.Unspecified)]
    public async Task FilterDate_ShouldCompareTheDateAsWritten_GivenAnyKind(DateTimeKind kind)
    {
        await this.SeedAroundNoon();
        (await SecondsFromNoon(this.Seeded().Filter("date_value", Operator.Equals,
            new DateTime(2024, 1, 1, 23, 30, 0, kind)))).Should().BeEquivalentTo(new[] { 0 });
    }

    [TestMethod]
    public async Task FilterDate_ShouldCompareTheDateAsWritten_GivenADateTimeOffsetBehindUtc()
    {
        await this.SeedAroundNoon();
        (await SecondsFromNoon(this.Seeded().Filter("date_value", Operator.Equals,
            new DateTimeOffset(2024, 1, 1, 23, 30, 0, TimeSpan.FromHours(-5))))).Should().BeEquivalentTo(new[] { 0 });
    }

    [TestMethod]
    public async Task FilterTime_ShouldCompareTheTimeOfDay_GivenATimeLiteral()
    {
        await this.SeedAroundNoon();
        (await SecondsFromNoon(this.Seeded().Filter("time_value", Operator.LessThanOrEqual, "12:00:00")))
            .Should().BeEquivalentTo(new[] { -1, 0 });
    }

    [TestMethod]
    public async Task Not_ShouldExcludeTheInstant_GivenALocalKind()
    {
        await this.SeedAroundNoon();
        (await SecondsFromNoon(this.Seeded().Not("timestamptz_value", Operator.Equals, NoonUtc.ToLocalTime())))
            .Should().BeEquivalentTo(new[] { -1, 1 });
    }

    [TestMethod]
    public async Task Or_ShouldSelectEitherSideOfNoon_GivenOffsetCriteria()
    {
        await this.SeedAroundNoon();
        (await SecondsFromNoon(this.Seeded().Or(new List<IPostgrestQueryFilter>
        {
            new QueryFilter<TemporalOffsetValue, DateTimeOffset>(row => row.TimestamptzValue!, Operator.LessThan,
                new DateTimeOffset(2024, 1, 1, 17, 0, 0, TimeSpan.FromHours(5))),
            new QueryFilter("timestamptz_value", Operator.GreaterThan, NoonUtc.ToLocalTime())
        }))).Should().BeEquivalentTo(new[] { -1, 1 });
    }
}
