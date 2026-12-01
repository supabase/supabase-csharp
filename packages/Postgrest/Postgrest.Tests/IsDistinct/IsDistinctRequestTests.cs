using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.IsDistinct;

/// <summary>
///     The query string an <see cref="Operator.IsDistinct" /> filter puts on the request.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class IsDistinctRequestTests : RequestApprovalFixture
{
    [TestMethod]
    public async Task Get_ShouldSendIsDistinctAsTheColumnParameter_GivenAValue()
    {
        await this.Client.Table<User>().Filter("favorite_name", Operator.IsDistinct, "Rex").Get();
        this.EmittedRequestQuery["favorite_name"].Should().Be("isdistinct.Rex");
    }

    [TestMethod]
    public async Task Get_ShouldSendNotIsNull_GivenANullCriterion()
    {
        await this.Client.Table<User>().Filter<string>("favorite_name", Operator.IsDistinct, null).Get();
        this.EmittedRequestQuery["favorite_name"].Should().Be("not.is.null",
            "PostgREST reads isdistinct.null as the text 'null', and IS DISTINCT FROM NULL is IS NOT NULL");
    }

    [TestMethod]
    public async Task Get_ShouldSendNegatedIsDistinct_GivenNotFilter()
    {
        await this.Client.Table<User>().Not("favorite_name", Operator.IsDistinct, "Rex").Get();
        this.EmittedRequestQuery["favorite_name"].Should().Be("not.isdistinct.Rex");
    }

    [TestMethod]
    public async Task Get_ShouldSendNotIsNull_GivenAFunctionCallFilterWithANullCriterion()
    {
        await this.Client.CallFunction<User>("list_users").Filter<string>("favorite_name", Operator.IsDistinct, null).Get();
        this.EmittedRequestQuery["favorite_name"].Should().Be("not.is.null");
    }
}
