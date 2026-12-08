using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Support;
using Supabase.Postgrest.WriteServerTime;

namespace Postgrest.Tests.WriteServerTime;

/// <summary>
///     The body a write puts on the wire for a column set to the server's time: the JSON string <c>now</c>, verbatim,
///     where a client-supplied time would go, in every write and every row.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ServerTimeRequestTests : RequestApprovalFixture
{
    private static readonly DateTime ClientTime = new(2026, 12, 8, 9, 30, 0, DateTimeKind.Utc);

    [TestMethod]
    public async Task InsertManyAsync_ShouldSendNowInEachRow_GivenServerTimeBesideClientTimes()
    {
        await this.Client.Table<SinkTimes>().InsertManyAsync(new[]
        {
            new SinkTimesValues("a", ServerTime.Now, ClientTime),
            new SinkTimesValues("b", null, ServerTime.Now)
        });
        await this.Verify(this.EmittedRequestBody).UseDirectory("Data");
    }

    [TestMethod]
    public async Task InsertAsync_ShouldSendNow_GivenServerTime()
    {
        await this.Client.Table<SinkTimes>().InsertAsync(new SinkTimesValues("a", ServerTime.Now, null));
        this.EmittedRequestBody.Should().Be("""{"string_value":"a","datetime_value":"now","datetime_value_1":null}""");
    }

    [TestMethod]
    public async Task UpsertManyAsync_ShouldSendNow_GivenServerTime()
    {
        await this.Client.Table<SinkTimes>().UpsertManyAsync(new[] { new SinkTimesValues("a", ServerTime.Now, null) });
        this.EmittedRequestBody.Should().Be("""[{"string_value":"a","datetime_value":"now","datetime_value_1":null}]""");
    }

    [TestMethod]
    public async Task UpdateAsync_ShouldSendNow_GivenServerTime()
    {
        await this.Client.Table<SinkTimes>().UpdateAsync(new SinkTimesValues("a", ServerTime.Now, null));
        this.EmittedRequestBody.Should().Be("""{"string_value":"a","datetime_value":"now","datetime_value_1":null}""");
    }

    [TestMethod]
    public async Task InsertAsync_ShouldSendTheClientTimeTheWayAColumnIs_GivenAClientTime()
    {
        await this.Client.Table<SinkTimes>().InsertAsync(new SinkTimesValues("a", ClientTime, null));
        this.EmittedRequestBody.Should().Be("""{"string_value":"a","datetime_value":"2026-12-08T09:30:00Z","datetime_value_1":null}""");
    }
}
