using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.LikeAll;

/// <summary>
///     The query string a <see cref="Operator.LikeAll" /> filter puts on the request.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class LikeAllRequestTests : RequestApprovalFixture
{
    [TestMethod]
    public async Task Get_ShouldSendLikeAllAsTheColumnParameter_GivenLikeAllFilter()
    {
        await this.Client.Table<User>().Filter("username", Operator.LikeAll, new List<string> { "%a%", "%o%" }).Get();
        this.EmittedRequestQuery["username"].Should().Be("like(all).{\"*a*\",\"*o*\"}");
    }

    [TestMethod]
    public async Task Get_ShouldSendNegatedLikeAll_GivenNotFilter()
    {
        await this.Client.Table<User>().Not("username", Operator.LikeAll, new List<string> { "%a%" }).Get();
        this.EmittedRequestQuery["username"].Should().Be("not.like(all).{\"*a*\"}");
    }
}
