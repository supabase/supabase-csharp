using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest;
using Supabase.Postgrest.Responses;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.Requests;

/// <summary>
///     Drives the local stack with <c>Prefer: timezone=Asia/Tokyo</c> in <see cref="ClientOptions.Headers" />: PostgREST
///     applies the caller's preference next to the count the read sends, and renders <c>timestamptz</c> values in that
///     time zone.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class CallerPreferStackTests
{
    private const string Timezone = "timezone=Asia/Tokyo";

    private readonly string label = Guid.NewGuid().ToString();

    [TestInitialize]
    public Task InsertARow() =>
        LocalStack.Client().Table<TemporalValue>()
            .Insert(new TemporalValue { Label = this.label, TimestamptzValue = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc) });

    [TestCleanup]
    public Task DeleteTheRow() =>
        LocalStack.Client().Table<TemporalValue>().Filter("label", Operator.Equals, this.label).Delete();

    [TestMethod]
    public async Task Get_ShouldHaveTheCallerTimezoneApplied_GivenClientOptionsPrefer() =>
        (await this.ReadWithTheCallerTimezone()).ResponseMessage!.Headers.GetValues("Preference-Applied").Single()
            .Should().Contain(Timezone, "the caller's preference reaches PostgREST next to the count the read sends");

    [TestMethod]
    public async Task Get_ShouldRenderTimestamptzInTheCallerTimezone_GivenClientOptionsPrefer() =>
        (await this.ReadWithTheCallerTimezone()).Content.Should().Contain("2024-01-01T09:00:00+09:00",
            "PostgREST renders timestamptz in the time zone the caller prefers");

    private Task<ModeledResponse<TemporalValue>> ReadWithTheCallerTimezone() =>
        LocalStack.Client(new ClientOptions { Headers = new Dictionary<string, string> { { "Prefer", Timezone } } })
            .Table<TemporalValue>().Filter("label", Operator.Equals, this.label).Get();
}
