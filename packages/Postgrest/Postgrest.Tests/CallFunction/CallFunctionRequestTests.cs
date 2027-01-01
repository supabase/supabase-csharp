using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Exceptions;
using Supabase.Postgrest.Models;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.CallFunction;

/// <summary>
///     The request a chained function call puts on the wire: a POST to the function's route with the arguments as
///     the JSON body, and the filters and modifiers as query parameters and headers.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class CallFunctionRequestTests : RequestApprovalFixture
{
    [TestMethod]
    public async Task Get_ShouldPostTheArgumentsAsTheBody_GivenArguments()
    {
        await this.Client.CallFunction<User>("list_users_by_status", new { wanted_status = "ONLINE", limit_to = 3 }).Get();
        await this.Verify(this.EmittedRequestBody).UseDirectory("Data");
    }

    [TestMethod]
    public async Task Get_ShouldPostToTheFunctionRoute()
    {
        await this.Client.CallFunction<User>("list_users_by_status").Get();
        (this.EmittedRequestMethod, this.EmittedRequestPath).Should().Be(("POST", "/rpc/list_users_by_status"));
    }

    [TestMethod]
    public async Task Get_ShouldEscapeTheFunctionNameAsOneSegment_GivenReservedCharacters()
    {
        await this.Client.CallFunction<User>("a b/c").Get();
        this.EmittedRequestPath.Should().Be("/rpc/a%20b%2Fc");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheFiltersAsQueryParameters()
    {
        await this.Client.CallFunction<User>("f")
            .Filter("username", Operator.ILike, "s%")
            .Where(user => user.Status == "ONLINE")
            .Not("age_range", Operator.Is, "null")
            .Get();
        var query = this.EmittedRequestQuery;
        (query["username"], query["status"], query["age_range"]).Should().Be(("ilike.s*", "eq.ONLINE", "not.is.null"));
    }

    [TestMethod]
    public async Task Get_ShouldSendAMatchOnTheEntries_GivenADictionary()
    {
        await this.Client.CallFunction<User>("f").Match(new Dictionary<string, string> { { "username", "supabot" } }).Get();
        this.EmittedRequestQuery["username"].Should().Be("eq.supabot");
    }

    [TestMethod]
    public async Task Get_ShouldSendAMatchOnThePrimaryKey_GivenAModel()
    {
        await this.Client.CallFunction<User>("f").Match(new User { Username = "supabot" }).Get();
        this.EmittedRequestQuery["username"].Should().Be("eq.supabot");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheLogicalGroups()
    {
        await this.Client.CallFunction<User>("f")
            .Or(new List<Supabase.Postgrest.Interfaces.IPostgrestQueryFilter>
                { new Supabase.Postgrest.QueryFilter("a", Operator.Equals, "1") })
            .And(new List<Supabase.Postgrest.Interfaces.IPostgrestQueryFilter>
                { new Supabase.Postgrest.QueryFilter("b", Operator.Equals, "2") })
            .Get();
        var query = this.EmittedRequestQuery;
        (query["or"], query["and"]).Should().Be(("(a.eq.1)", "(b.eq.2)"));
    }

    [TestMethod]
    public async Task Get_ShouldSendTheSelectionOrderAndWindow()
    {
        await this.Client.CallFunction<User>("f")
            .Select(user => new object[] { user.Username!, user.Status! })
            .Order(user => user.Username!, Ordering.Descending)
            .Order("messages", "id", Ordering.Ascending)
            .Limit(2)
            .Offset(4)
            .Get();
        var query = this.EmittedRequestQuery;
        (query["select"], query["order"], query["limit"], query["offset"])
            .Should().Be(("username,status", "username.desc.nullsfirst,messages(id).asc.nullsfirst", "2", "4"));
    }

    [TestMethod]
    public async Task Get_ShouldSendTheSelectionString_GivenAString()
    {
        await this.Client.CallFunction<User>("f").Select("username").Get();
        this.EmittedRequestQuery["select"].Should().Be("username");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheRangeAsAHeader()
    {
        await this.Client.CallFunction<User>("f").Range(5, 9).Get();
        this.EmittedRequestHeader("Range").Should().Be("5-9");
    }

    [TestMethod]
    public async Task Get_ShouldSendAnOpenRange_GivenOnlyAStart()
    {
        await this.Client.CallFunction<User>("f").Range(5).Get();
        this.EmittedRequestHeader("Range").Should().Be("5-");
    }

    [TestMethod]
    public async Task Get_ShouldAskForTheCount_GivenACountType()
    {
        await this.Client.CallFunction<User>("f").Get(countType: CountType.Exact);
        this.EmittedRequestHeader("Prefer").Should().Be("count=exact");
    }

    [TestMethod]
    public async Task SingleOrThrowAsync_ShouldAskForASingleObject()
    {
        var act = () => this.Client.CallFunction<User>("f").SingleOrThrowAsync();
        await act.Should().ThrowAsync<PostgrestException>();
        this.EmittedRequestHeader("Accept").Should().Be("application/vnd.pgrst.object+json");
    }

    [TestMethod]
    public async Task Get_ShouldPutNullsFirst_GivenNoNullPosition()
    {
        await this.Client.CallFunction<User>("f").Order("username", Ordering.Ascending).Get();
        this.EmittedRequestQuery["order"].Should().Be("username.asc.nullsfirst");
    }

    [TestMethod]
    public async Task Get_ShouldPutNullsLast_GivenANullPosition()
    {
        await this.Client.CallFunction<User>("f").Order("username", Ordering.Ascending, NullPosition.Last).Get();
        this.EmittedRequestQuery["order"].Should().Be("username.asc.nullslast");
    }

    [TestMethod]
    public async Task Get_ShouldMergeTheClientHeaders_GivenAHeadersCallback()
    {
        this.Client.GetHeaders = () => new Dictionary<string, string> { { "Authorization", "Bearer token" } };
        await this.Client.CallFunction<User>("f").Get();
        this.EmittedRequestHeader("Authorization").Should().Be("Bearer token");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheEnumNameOfAWhereFilter_GivenEnumsAsStrings()
    {
        this.Client.Options.SerializeEnumsAsStrings = true;
        await this.Client.CallFunction<Shift>("f").Where(shift => shift.Day == DayOfWeek.Friday).Get();
        this.EmittedRequestQuery["day"].Should().Be("eq.Friday");
    }

    [Table("shifts")]
    private class Shift : BaseModel
    {
        [Column("day")] public DayOfWeek Day { get; set; }
    }
}
