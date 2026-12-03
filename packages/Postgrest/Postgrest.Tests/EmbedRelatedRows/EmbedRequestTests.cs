using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Common;

namespace Postgrest.Tests.EmbedRelatedRows;

/// <summary>
///     The <c>select</c> parameter an <c>Embed</c> puts on a table read and on a chained function call.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class EmbedRequestTests : RequestApprovalFixture
{
    [TestMethod]
    public async Task Get_ShouldSendTheEmbedAfterTheColumns_GivenSelectAndEmbed()
    {
        await this.Client.Table<Channel>().Select("id,slug").Embed(RelatedRows.Of("messages").Select("id")).Get();
        this.EmittedRequestQuery["select"].Should().Be("id,slug,messages(id)");
    }

    [TestMethod]
    public async Task Get_ShouldSelectEveryColumnOfTheParent_GivenOnlyAnEmbed()
    {
        await this.Client.Table<Channel>().Embed(RelatedRows.Of("messages").Select("id")).Get();
        this.EmittedRequestQuery["select"].Should().Be("*,messages(id)");
    }

    [TestMethod]
    public async Task Get_ShouldSendEveryEmbedInOrder_GivenSeveralEmbeds()
    {
        await this.Client.Table<Channel>().Select("slug")
            .Embed(RelatedRows.Of("messages").As("posts"))
            .Embed(RelatedRows.Of("messages").As("firstPosts").Select("id"))
            .Get();
        this.EmittedRequestQuery["select"].Should().Be("slug,posts:messages(*),firstPosts:messages(id)");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheWholeEmbeddingTree()
    {
        await this.Client.Table<Channel>().Select("slug").Embed(
            RelatedRows.Of("messages").As("posts").Through("messages_channel_id_fkey")
                .Joined(ReferenceAttribute.JoinType.Inner).Select("id", "message")
                .Embedding(RelatedRows.Of("users").Select("username").Spread())).Get();
        await this.Verify(this.EmittedRequestQuery["select"]).UseDirectory("Data");
    }

    [TestMethod]
    public async Task Get_ShouldDropThePendingEmbeds_GivenAnEarlierTerminal()
    {
        var table = this.Client.Table<Channel>().Embed(RelatedRows.Of("messages"));
        await table.Get();
        await table.Get();
        this.EmittedRequestQueryOfLast.AllKeys.Should().NotContain("select");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheEmbed_GivenAChainedFunctionCall()
    {
        await this.Client.CallFunction<User>("list_users_by_status").Select("username")
            .Embed(RelatedRows.Of("messages").Select("id")).Get();
        this.EmittedRequestQuery["select"].Should().Be("username,messages(id)");
    }

    [TestMethod]
    public async Task Get_ShouldDropThePendingEmbeds_GivenAnEarlierFunctionCallTerminal()
    {
        var call = this.Client.CallFunction<User>("f").Embed(RelatedRows.Of("messages"));
        await call.Get();
        await call.Get();
        this.EmittedRequestQueryOfLast.AllKeys.Should().NotContain("select");
    }
}
