using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest.Interfaces;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.TemporalValues;

/// <summary>
///     Which rows a LINQ <c>Where</c> selects on each Postgres date and time column, for every
///     <see cref="DateTimeKind" /> and for a <see cref="DateTimeOffset" /> with a non-zero offset (issue #339), and the
///     <c>DateTime.Now</c> comparison of supabase-community/postgrest-csharp#76.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class TemporalValueWhereTests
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
        LocalStack.Client().Table<TemporalValue>().Where(row => row.Label == this.label);

    private static async Task<IEnumerable<int>> SecondsFromNoon(IPostgrestTable<TemporalValue> query) =>
        (await query.Get()).Models.Select(row => (int) (row.TimestampValue!.Value - Noon).TotalSeconds);

    [TestMethod]
    [DataRow(DateTimeKind.Utc)]
    [DataRow(DateTimeKind.Local)]
    [DataRow(DateTimeKind.Unspecified)]
    public async Task WhereTimestamp_ShouldCompareTheWallClock_GivenAnyKind(DateTimeKind kind)
    {
        await this.SeedAroundNoon();
        var noon = DateTime.SpecifyKind(Noon, kind);
        (await SecondsFromNoon(this.Seeded().Where(row => row.TimestampValue > noon))).Should().BeEquivalentTo(new[] { 1 });
    }

    [TestMethod]
    [DataRow(DateTimeKind.Utc)]
    [DataRow(DateTimeKind.Local)]
    public async Task WhereTimestamptz_ShouldCompareTheInstant_GivenAKindWithAnOffset(DateTimeKind kind)
    {
        await this.SeedAroundNoon();
        var noon = kind == DateTimeKind.Local ? NoonUtc.ToLocalTime() : NoonUtc;
        (await SecondsFromNoon(this.Seeded().Where(row => row.TimestamptzValue <= noon)))
            .Should().BeEquivalentTo(new[] { -1, 0 });
    }

    [TestMethod]
    public async Task WhereTimestamptz_ShouldCompareTheInstant_GivenADateTimeOffset()
    {
        await this.SeedAroundNoon();
        var noon = new DateTimeOffset(2024, 1, 1, 17, 0, 0, TimeSpan.FromHours(5));
        var rows = await LocalStack.Client().Table<TemporalOffsetValue>()
            .Where(row => row.Label == this.label && row.TimestamptzValue >= noon).Get();
        rows.Models.Select(row => row.TimestamptzValue).Should().BeEquivalentTo(new DateTimeOffset?[]
        {
            new DateTimeOffset(NoonUtc), new DateTimeOffset(NoonUtc.AddSeconds(1))
        });
    }

    [TestMethod]
    [DataRow(DateTimeKind.Utc)]
    [DataRow(DateTimeKind.Local)]
    [DataRow(DateTimeKind.Unspecified)]
    public async Task WhereDate_ShouldCompareTheDateAsWritten_GivenAnyKind(DateTimeKind kind)
    {
        await this.SeedAroundNoon();
        var lateEvening = new DateTime(2024, 1, 1, 23, 30, 0, kind);
        (await SecondsFromNoon(this.Seeded().Where(row => row.DateValue == lateEvening)))
            .Should().BeEquivalentTo(new[] { 0 });
    }

    [TestMethod]
    public async Task WhereTime_ShouldCompareTheTimeOfDay_GivenATimeSpan()
    {
        await this.SeedAroundNoon();
        var noon = Noon.TimeOfDay;
        (await SecondsFromNoon(this.Seeded().Where(row => row.TimeValue >= noon))).Should().BeEquivalentTo(new[] { 0, 1 });
    }

    [TestMethod]
    public async Task WhereTimestamp_ShouldSelectTheSameRowsAsADayFilter_GivenDateTimeNow()
    {
        var now = DateTime.Now;
        await LocalStack.Client().Table<TemporalValue>().Insert(new[] { now.AddDays(-2), now }.Select(moment =>
            new TemporalValue { Label = this.label, TimestampValue = moment }).ToList());
        var dayBefore = now.AddDays(-1);
        var byWhere = await this.Seeded().Where(row => row.TimestampValue >= dayBefore.Date).Get();
        var byDay = await LocalStack.Client().Table<TemporalValue>().Filter("label", Operator.Equals, this.label)
            .Filter("timestamp_value", Operator.GreaterThanOrEqual,
                dayBefore.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Get();
        byWhere.Models.Select(row => row.Id).Should().ContainSingle().And.Equal(byDay.Models.Select(row => row.Id));
    }
}
