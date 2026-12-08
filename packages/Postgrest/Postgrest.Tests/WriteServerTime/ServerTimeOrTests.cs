using System;
using System.Text.Json;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Postgrest.WriteServerTime;

namespace Postgrest.Tests.WriteServerTime;

/// <summary>
///     A date or time column's value that is either a time from the client or the database server's current time:
///     how each serializes and reads back, and when two are equal.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class ServerTimeOrTests
{
    private static readonly DateTimeOffset ClientTime = new(2026, 12, 8, 9, 30, 0, TimeSpan.FromHours(1));

    [TestMethod]
    public void Serialize_ShouldWriteNow_GivenTheServerTime() =>
        JsonSerializer.Serialize<ServerTimeOr<DateTimeOffset>>(ServerTime.Now).Should().Be("\"now\"");

    [TestMethod]
    public void Serialize_ShouldWriteTheValueAsItsTypeIs_GivenAClientTime() =>
        JsonSerializer.Serialize<ServerTimeOr<DateTimeOffset>>(ClientTime).Should().Be(JsonSerializer.Serialize(ClientTime));

    [TestMethod]
    public void Serialize_ShouldWriteNull_GivenNoValue() =>
        JsonSerializer.Serialize<ServerTimeOr<DateTimeOffset>?>(null).Should().Be("null");

    [TestMethod]
    public void Deserialize_ShouldReadTheServerTime_GivenNow() =>
        JsonSerializer.Deserialize<ServerTimeOr<DateTimeOffset>>("\"now\"").Should().Be((ServerTimeOr<DateTimeOffset>) ServerTime.Now);

    [TestMethod]
    public void Deserialize_ShouldReadTheClientTime_GivenATime() =>
        JsonSerializer.Deserialize<ServerTimeOr<DateTimeOffset>>(JsonSerializer.Serialize(ClientTime))
            .Should().Be((ServerTimeOr<DateTimeOffset>) ClientTime);

    [TestMethod]
    public void Equals_ShouldBeTrue_GivenTheSameClientTime() =>
        ((ServerTimeOr<DateTimeOffset>) ClientTime == ClientTime).Should().BeTrue();

    [TestMethod]
    public void Equals_ShouldBeTrue_GivenTheServerTimeTwice() =>
        ((ServerTimeOr<DateTimeOffset>) ServerTime.Now == ServerTime.Now).Should().BeTrue();

    [TestMethod]
    public void Equals_ShouldBeFalse_GivenTheServerTimeAndTheDefaultClientTime() =>
        ((ServerTimeOr<DateTimeOffset>) ServerTime.Now != default(DateTimeOffset)).Should().BeTrue(
            "the server time is not a client time, not even the default one");

    [TestMethod]
    public void Equals_ShouldBeFalse_GivenAnotherClientTime() =>
        ((ServerTimeOr<DateTimeOffset>) ClientTime).Equals((object) (ServerTimeOr<DateTimeOffset>) ClientTime.AddSeconds(1))
        .Should().BeFalse();

    [TestMethod]
    public void Equals_ShouldBeFalse_GivenAnotherType() =>
        ((ServerTimeOr<DateTimeOffset>) ClientTime).Equals((object) ClientTime).Should().BeFalse("a boxed DateTimeOffset is not a ServerTimeOr");

    [TestMethod]
    public void GetHashCode_ShouldBeEqual_GivenEqualValues() =>
        ((ServerTimeOr<DateTimeOffset>) ClientTime).GetHashCode()
        .Should().Be(((ServerTimeOr<DateTimeOffset>) ClientTime).GetHashCode());

    [TestMethod]
    public void GetHashCode_ShouldDiffer_GivenTheServerTimeAndTheDefaultClientTime() =>
        ((ServerTimeOr<DateTimeOffset>) ServerTime.Now).GetHashCode()
        .Should().NotBe(((ServerTimeOr<DateTimeOffset>) default(DateTimeOffset)).GetHashCode());

    [TestMethod]
    public void ToString_ShouldBeNow_GivenTheServerTime() =>
        ((ServerTimeOr<DateTimeOffset>) ServerTime.Now).ToString().Should().Be("now");

    [TestMethod]
    public void ToString_ShouldBeTheValue_GivenAClientTime() =>
        ((ServerTimeOr<DateTimeOffset>) ClientTime).ToString().Should().Be(ClientTime.ToString());
}
