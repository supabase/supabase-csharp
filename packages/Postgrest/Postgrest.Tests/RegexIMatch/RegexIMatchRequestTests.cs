using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.RegexIMatch;

/// <summary>
///     The query string a <see cref="Operator.RegexIMatch" /> filter puts on the request.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class RegexIMatchRequestTests : RequestApprovalFixture
{
    [TestMethod]
    public async Task Get_ShouldSendIMatchAsTheColumnParameter_GivenRegexIMatchFilter()
    {
        await this.Client.Table<User>().Filter("username", Operator.RegexIMatch, "^KIWI.*%").Get();
        this.EmittedRequestQuery["username"].Should().Be("imatch.^KIWI.*%");
    }

    [TestMethod]
    public async Task Get_ShouldSendNegatedIMatch_GivenNotFilter()
    {
        await this.Client.Table<User>().Not("username", Operator.RegexIMatch, "^KIWI").Get();
        this.EmittedRequestQuery["username"].Should().Be("not.imatch.^KIWI");
    }

    [TestMethod]
    public async Task Get_ShouldSendIMatchAsTheColumnParameter_GivenAFunctionCallFilter()
    {
        await this.Client.CallFunction<User>("list_users").Filter("username", Operator.RegexIMatch, "^KIWI").Get();
        this.EmittedRequestQuery["username"].Should().Be("imatch.^KIWI");
    }
}
