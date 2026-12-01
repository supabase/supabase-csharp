using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.ILikeAny;

/// <summary>
///     The query string a <see cref="Operator.ILikeAny" /> filter puts on the request.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ILikeAnyRequestTests : RequestApprovalFixture
{
    [TestMethod]
    public async Task Get_ShouldSendILikeAnyAsTheColumnParameter_GivenILikeAnyFilter()
    {
        await this.Client.Table<User>().Filter("username", Operator.ILikeAny, new List<string> { "%a%", "%o%" }).Get();
        this.EmittedRequestQuery["username"].Should().Be("ilike(any).{\"*a*\",\"*o*\"}");
    }

    [TestMethod]
    public async Task Get_ShouldSendNegatedILikeAny_GivenNotFilter()
    {
        await this.Client.Table<User>().Not("username", Operator.ILikeAny, new List<string> { "%a%" }).Get();
        this.EmittedRequestQuery["username"].Should().Be("not.ilike(any).{\"*a*\"}");
    }
}
