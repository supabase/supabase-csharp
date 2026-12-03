using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;

namespace Postgrest.Tests.QueryParameters;

/// <summary>
///     The <c>Range</c> header a table puts on the request.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class RowWindowRequestTests : RequestApprovalFixture
{
    [TestMethod]
    public async Task Get_ShouldSendAnOpenEndedRange_GivenOnlyAStart()
    {
        await this.Client.Table<User>().Range(5).Get();
        this.EmittedRequestHeader("Range").Should().Be("5-");
    }

    [TestMethod]
    public async Task Get_ShouldSendABoundedRange_GivenAStartAndAnEnd()
    {
        await this.Client.Table<User>().Range(5, 9).Get();
        this.EmittedRequestHeader("Range").Should().Be("5-9");
    }

    [TestMethod]
    public async Task GetCsvAsync_ShouldSendABoundedRange_GivenAStartAndAnEnd()
    {
        await this.Client.Table<User>().Range(5, 9).GetCsvAsync();
        this.EmittedRequestHeader("Range").Should().Be("5-9");
    }
}
