using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Support;
using Postgrest.Tests.TypedQueries.Database;
using Supabase.Postgrest.WriteServerTime;

namespace Postgrest.Tests.TypedQueries;

/// <summary>
///     The bodies the generated insert and update records put on the wire when a date or time column is set to the
///     server's time: <c>"now"</c>, verbatim, where a time from the client would go, in every row.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class GeneratedServerTimeRequestTests : RequestApprovalFixture
{
    private static readonly DateTime ClientTime = new(2026, 12, 8, 9, 30, 0, DateTimeKind.Utc);

    [TestMethod]
    public async Task InsertManyAsync_ShouldSendNowInEachRow_GivenServerTimeBesideClientTimes()
    {
        await this.Client.Table<TypegenBooks>().InsertManyAsync(new[]
        {
            new TypegenBooksInsert(1, "First") { UpdatedAt = ServerTime.Now, PublishedOn = ClientTime },
            new TypegenBooksInsert(1, "Second") { CreatedAt = ServerTime.Now, PublishedOn = ServerTime.Now, UpdatedAt = null }
        });
        await this.Verify(this.EmittedRequestBody).UseDirectory("Data");
    }

    [TestMethod]
    public async Task UpdateAsync_ShouldSendNow_GivenServerTime()
    {
        await this.Client.Table<TypegenReviews>().UpdateAsync(new TypegenReviewsUpdate { ReadTime = ServerTime.Now });
        this.EmittedRequestBody.Should().Be("""{"read_time":"now"}""");
    }
}
