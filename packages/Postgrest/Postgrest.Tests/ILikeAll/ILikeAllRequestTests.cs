using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.ILikeAll;

/// <summary>
///     The query string a <see cref="Operator.ILikeAll" /> filter puts on the request.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ILikeAllRequestTests : RequestApprovalFixture
{
    [TestMethod]
    public async Task Get_ShouldSendILikeAllAsTheColumnParameter_GivenILikeAllFilter()
    {
        await this.Client.Table<User>().Filter("username", Operator.ILikeAll, new List<string> { "%a%", "%o%" }).Get();
        this.EmittedRequestQuery["username"].Should().Be("ilike(all).{\"*a*\",\"*o*\"}");
    }

    [TestMethod]
    public async Task Get_ShouldSendNegatedILikeAll_GivenNotFilter()
    {
        await this.Client.Table<User>().Not("username", Operator.ILikeAll, new List<string> { "%a%" }).Get();
        this.EmittedRequestQuery["username"].Should().Be("not.ilike(all).{\"*a*\"}");
    }
}
