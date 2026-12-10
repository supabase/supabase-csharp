using System;
using System.Collections.Generic;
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
///     <see cref="DateOnly" /> and <see cref="TimeOnly" /> criteria against <c>date</c> and <c>time</c> columns: each
///     test seeds a second before, at, and a second after noon, one day apart, under its own label.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class TemporalDayValueFilterTests
{
    private static readonly TimeOnly Noon = new(12, 0, 0);
    private static readonly DateOnly NewYear = new(2024, 1, 1);

    private readonly string label = Guid.NewGuid().ToString();

    private async Task SeedAroundNoon() =>
        await LocalStack.Client().Table<TemporalDayValue>().Insert(new[] { -1, 0, 1 }.Select(offset => new TemporalDayValue
        {
            Label = this.label,
            DateValue = NewYear.AddDays(offset),
            TimeValue = Noon.Add(TimeSpan.FromSeconds(offset))
        }).ToList());

    private IPostgrestTable<TemporalDayValue> Seeded() =>
        LocalStack.Client().Table<TemporalDayValue>().Filter("label", Operator.Equals, this.label);

    private static async Task<IEnumerable<TimeOnly?>> Times(IPostgrestTable<TemporalDayValue> query) =>
        (await query.Get()).Models.Select(row => row.TimeValue);

    [TestMethod]
    public async Task FilterTime_ShouldMatchToTheSecond_GivenATimeOnly()
    {
        await this.SeedAroundNoon();
        (await Times(this.Seeded().Filter("time_value", Operator.Equals, Noon.Add(TimeSpan.FromSeconds(1)))))
            .Should().Equal(Noon.Add(TimeSpan.FromSeconds(1)));
    }

    [TestMethod]
    public async Task WhereTime_ShouldMatchToTheSecond_GivenATimeOnly()
    {
        await this.SeedAroundNoon();
        var beforeNoon = Noon.Add(TimeSpan.FromSeconds(-1));
        (await Times(this.Seeded().Where(row => row.TimeValue == beforeNoon))).Should().Equal(beforeNoon);
    }

    [TestMethod]
    public async Task FilterDate_ShouldMatchTheDay_GivenADateOnly()
    {
        await this.SeedAroundNoon();
        (await this.Seeded().Filter("date_value", Operator.GreaterThan, NewYear).Get()).Models
            .Select(row => row.DateValue).Should().Equal(NewYear.AddDays(1));
    }
}
