using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.TemporalValues;

/// <summary>
///     What a value written to each Postgres date and time column reads back as, for every
///     <see cref="DateTimeKind" /> and for a <see cref="DateTimeOffset" /> with a non-zero offset (issue #339). The
///     local stack's session time zone is UTC; a local-kind value is compared by instant or date, which holds in any
///     machine time zone.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class TemporalValueRoundTripTests
{
    private static readonly TimeSpan FiveHoursAhead = TimeSpan.FromHours(5);

    private readonly string label = Guid.NewGuid().ToString();

    private async Task<TemporalValue> RoundTrip(TemporalValue value)
    {
        value.Label = this.label;
        await LocalStack.Client().Table<TemporalValue>().Insert(value);
        return await this.ReadBack();
    }

    private async Task<TemporalValue> ReadBack() =>
        (await LocalStack.Client().Table<TemporalValue>().Filter("label", Operator.Equals, this.label).Get()).Models.Single();

    private async Task<TemporalOffsetValue> RoundTrip(TemporalOffsetValue value)
    {
        value.Label = this.label;
        await LocalStack.Client().Table<TemporalOffsetValue>().Insert(value);
        return (await LocalStack.Client().Table<TemporalOffsetValue>().Filter("label", Operator.Equals, this.label).Get())
            .Models.Single();
    }

    [TestMethod]
    [DataRow(DateTimeKind.Utc)]
    [DataRow(DateTimeKind.Local)]
    [DataRow(DateTimeKind.Unspecified)]
    public async Task Timestamp_ShouldKeepTheWallClockAsUnspecified_GivenAnyKind(DateTimeKind kind) =>
        (await this.RoundTrip(new TemporalValue { TimestampValue = new DateTime(2024, 1, 1, 12, 0, 0, kind) }))
            .TimestampValue.Should().Be(new DateTime(2024, 1, 1, 12, 0, 0)).And.BeIn(DateTimeKind.Unspecified);

    [TestMethod]
    public async Task Timestamp_ShouldDropTheOffset_GivenADateTimeOffset()
    {
        await this.RoundTrip(new TemporalOffsetValue
        {
            TimestampValue = new DateTimeOffset(2024, 1, 1, 12, 0, 0, FiveHoursAhead)
        });
        (await this.ReadBack()).TimestampValue.Should().Be(new DateTime(2024, 1, 1, 12, 0, 0));
    }

    [TestMethod]
    [DataRow(DateTimeKind.Utc)]
    [DataRow(DateTimeKind.Local)]
    public async Task Timestamptz_ShouldKeepTheInstant_GivenAKindWithAnOffset(DateTimeKind kind)
    {
        var written = new DateTime(2024, 1, 1, 12, 0, 0, kind);
        (await this.RoundTrip(new TemporalValue { TimestamptzValue = written }))
            .TimestamptzValue!.Value.ToUniversalTime().Should().Be(written.ToUniversalTime());
    }

    [TestMethod]
    public async Task Timestamptz_ShouldReadTheValueAsUtc_GivenAnUnspecifiedKind() =>
        (await this.RoundTrip(new TemporalValue { TimestamptzValue = new DateTime(2024, 1, 1, 12, 0, 0) }))
            .TimestamptzValue!.Value.ToUniversalTime().Should().Be(new DateTime(2024, 1, 1, 12, 0, 0, DateTimeKind.Utc));

    [TestMethod]
    public async Task Timestamptz_ShouldReadAsLocalKind_GivenAUtcValue() =>
        (await this.RoundTrip(new TemporalValue { TimestamptzValue = new DateTime(2024, 1, 1, 12, 0, 0, DateTimeKind.Utc) }))
            .TimestamptzValue.Should().BeIn(DateTimeKind.Local);

    [TestMethod]
    public async Task Timestamptz_ShouldKeepTheInstantInTheSessionOffset_GivenADateTimeOffset() =>
        (await this.RoundTrip(new TemporalOffsetValue
        {
            TimestamptzValue = new DateTimeOffset(2024, 1, 1, 12, 0, 0, FiveHoursAhead)
        })).TimestamptzValue.Should().BeExactly(new DateTimeOffset(2024, 1, 1, 7, 0, 0, TimeSpan.Zero));

    [TestMethod]
    [DataRow(DateTimeKind.Utc)]
    [DataRow(DateTimeKind.Local)]
    [DataRow(DateTimeKind.Unspecified)]
    public async Task Date_ShouldKeepTheDateAsWritten_GivenAnyKind(DateTimeKind kind) =>
        (await this.RoundTrip(new TemporalValue { DateValue = new DateTime(2024, 1, 1, 23, 30, 0, kind) }))
            .DateValue.Should().Be(new DateTime(2024, 1, 1)).And.BeIn(DateTimeKind.Unspecified);

    [TestMethod]
    public async Task Date_ShouldKeepTheDateAsWritten_GivenADateTimeOffsetBehindUtc()
    {
        await this.RoundTrip(new TemporalOffsetValue
        {
            DateValue = new DateTimeOffset(2024, 1, 1, 23, 30, 0, TimeSpan.FromHours(-5))
        });
        (await this.ReadBack()).DateValue.Should().Be(new DateTime(2024, 1, 1));
    }

    [TestMethod]
    public async Task Time_ShouldKeepTheTimeOfDay_GivenATimeSpan() =>
        (await this.RoundTrip(new TemporalValue { TimeValue = new TimeSpan(0, 12, 34, 56, 500) }))
            .TimeValue.Should().Be(new TimeSpan(0, 12, 34, 56, 500));

    [TestMethod]
    public async Task Timetz_ShouldKeepTheOffset_GivenATimeWithOffsetLiteral() =>
        (await this.RoundTrip(new TemporalValue { TimetzValue = "12:34:56+05" }))
            .TimetzValue.Should().Be("12:34:56+05");
}
