using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.LikeAny;

/// <summary>
///     The query string a <see cref="Operator.LikeAny" /> filter puts on the request.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class LikeAnyRequestTests : RequestApprovalFixture
{
    [TestMethod]
    public async Task Get_ShouldSendLikeAnyAsTheColumnParameter_GivenLikeAnyFilter()
    {
        await this.Client.Table<User>().Filter("username", Operator.LikeAny, new List<string> { "super%", "kiwi%" }).Get();
        this.EmittedRequestQuery["username"].Should().Be("like(any).{\"super*\",\"kiwi*\"}");
    }

    [TestMethod]
    public async Task Get_ShouldSendNegatedLikeAny_GivenNotFilter()
    {
        await this.Client.Table<User>().Not("username", Operator.LikeAny, new List<string> { "super%" }).Get();
        this.EmittedRequestQuery["username"].Should().Be("not.like(any).{\"super*\"}");
    }
}
