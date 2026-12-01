using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;

namespace Postgrest.Tests.RawFilter;

/// <summary>
///     The query string a raw <c>Filter(column, op, criterion)</c> puts on the request, on a table and on a
///     function call.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class RawFilterRequestTests : RequestApprovalFixture
{
    [TestMethod]
    public async Task Get_ShouldSendTheRawFilterAsTheColumnParameter_GivenATable()
    {
        await this.Client.Table<User>().Filter("tags", "cs", "{\"a\",\"b\"}").Get();
        this.EmittedRequestQuery["tags"].Should().Be("cs.{\"a\",\"b\"}");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheRawFilterAsTheColumnParameter_GivenAFunctionCall()
    {
        await this.Client.CallFunction<User>("list_users").Filter("username", "not.in", "(\"supabot\")").Get();
        this.EmittedRequestQuery["username"].Should().Be("not.in.(\"supabot\")");
    }
}
