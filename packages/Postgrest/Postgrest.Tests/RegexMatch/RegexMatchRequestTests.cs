using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.RegexMatch;

/// <summary>
///     The query string a <see cref="Operator.RegexMatch" /> filter puts on the request.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class RegexMatchRequestTests : RequestApprovalFixture
{
    [TestMethod]
    public async Task Get_ShouldSendMatchAsTheColumnParameter_GivenRegexMatchFilter()
    {
        await this.Client.Table<User>().Filter("username", Operator.RegexMatch, "^kiwi.*%").Get();
        this.EmittedRequestQuery["username"].Should().Be("match.^kiwi.*%");
    }

    [TestMethod]
    public async Task Get_ShouldSendNegatedMatch_GivenNotFilter()
    {
        await this.Client.Table<User>().Not("username", Operator.RegexMatch, "^kiwi").Get();
        this.EmittedRequestQuery["username"].Should().Be("not.match.^kiwi");
    }

    [TestMethod]
    public async Task Get_ShouldSendMatchAsTheColumnParameter_GivenAFunctionCallFilter()
    {
        await this.Client.CallFunction<User>("list_users").Filter("username", Operator.RegexMatch, "^kiwi").Get();
        this.EmittedRequestQuery["username"].Should().Be("match.^kiwi");
    }
}
