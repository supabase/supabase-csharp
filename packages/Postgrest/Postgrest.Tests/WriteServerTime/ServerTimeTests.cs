using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Support;
using Supabase.Postgrest.WriteServerTime;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.WriteServerTime;

/// <summary>
///     Writing the database server's current time into the <c>timestamp</c> columns of <c>kitchen_sink</c> against a
///     live PostgREST. PostgreSQL reads <c>now</c> at the start of the transaction, so every column and row of one
///     request gets the same time. Each test writes rows tagged with its own marker and removes them.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class ServerTimeTests
{
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(1);
    private static readonly DateTime LongAgo = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly string marker = $"server-time-{Guid.NewGuid():N}";

    [TestCleanup]
    public Task RemoveTheWrittenRows() =>
        LocalStack.Client().Table<SinkTimes>().Filter("string_value", Operator.Like, $"{this.marker}%").Delete();

    private async Task<SinkTimes[]> Written() =>
        (await LocalStack.Client().Table<SinkTimes>().Filter("string_value", Operator.Like, $"{this.marker}%").Get()).Models.ToArray();

    private static DateTime?[] TimesOf(SinkTimes[] rows) =>
        rows.SelectMany(row => new[] { row.First, row.Second }).ToArray();

    [TestMethod]
    public async Task InsertAsync_ShouldWriteTheServerTimeIntoEachColumn()
    {
        await LocalStack.Client().Table<SinkTimes>().InsertAsync(new SinkTimesValues(this.marker, ServerTime.Now, ServerTime.Now));
        var times = TimesOf(await this.Written());
        using var scope = new AssertionScope();
        times.Should().AllBeEquivalentTo(times[0], "now is read once per transaction");
        times[0]!.Value.Should().BeCloseTo(DateTime.UtcNow, ClockSkew, "the database server writes its own clock");
    }

    [TestMethod]
    public async Task InsertManyAsync_ShouldWriteOneServerTimeIntoEveryRow()
    {
        await LocalStack.Client().Table<SinkTimes>().InsertManyAsync(new[]
        {
            new SinkTimesValues($"{this.marker}-a", ServerTime.Now, null),
            new SinkTimesValues($"{this.marker}-b", ServerTime.Now, ServerTime.Now)
        });
        var times = TimesOf(await this.Written()).Where(time => time != null).ToArray();
        times.Should().HaveCount(3).And.AllBeEquivalentTo(times[0], "every row of one request is written in one transaction");
    }

    [TestMethod]
    public async Task UpdateAsync_ShouldReplaceTheColumnWithTheServerTime()
    {
        await LocalStack.Client().Table<SinkTimes>().InsertAsync(new SinkTimesValues(this.marker, LongAgo, LongAgo));
        await LocalStack.Client().Table<SinkTimes>().Filter("string_value", Operator.Equals, this.marker)
            .UpdateAsync(new SinkTimesValues(this.marker, ServerTime.Now, LongAgo));
        (await this.Written()).Should().ContainSingle().Which.First!.Value.Should().BeCloseTo(DateTime.UtcNow, ClockSkew);
    }
}
