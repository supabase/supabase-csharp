#region

using System.Net.Http;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using WireMock.RequestBuilders;

#endregion

namespace Gotrue.Tests.Admin;

/// <summary>
///     <c>AdminClient</c> invites, generates links and sends the obsolete <c>Update</c> with the request each endpoint
///     expects, authenticated by the service key.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class AdminClientContractTests
{
    private const string ServiceKey = "service-role-jwt";

    private MockGotrueServer server = null!;
    private AdminClient admin = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        this.server = new MockGotrueServer();
        this.admin = new AdminClient(ServiceKey, new ClientOptions { Url = this.server.Url });
    }

    [TestCleanup]
    public void TestCleanup() => this.server.Dispose();

    [TestMethod]
    public async Task InviteUserByEmail_ShouldPostTheEmailToInvite_GivenAnEmail()
    {
        this.server.StubJson(Request.Create().WithPath("/invite").UsingPost(), "{}");
        await this.admin.InviteUserByEmailAsync("invited@example.com");
        this.server.VerifySingleReceivedRequest().WithPath("/invite").WithExactJsonBody("email", "invited@example.com").WithHeader("Authorization", $"Bearer {ServiceKey}");
    }

    [TestMethod]
    public async Task InviteUserByEmail_ShouldReturnTheInvitedUser_GivenAnEmail()
    {
        this.server.StubJson(Request.Create().WithPath("/invite").UsingPost(), """{ "id": "user-1", "email": "invited@example.com" }""");
        (await this.admin.InviteUserByEmailAsync("invited@example.com"))!.Id.Should().Be("user-1", "the server answers an invite with the user it created");
    }

    [TestMethod]
    public async Task GenerateLink_ShouldPostTheOptionsAndReturnTheLink_GivenAMagicLink()
    {
        this.server.StubJson(Request.Create().WithPath("/admin/generate_link").UsingPost(), """{ "id": "user-1", "action_link": "https://example.com/verify?token=abc", "email_otp": "123456" }""");
        var link = await this.admin.GenerateLinkAsync(new GenerateLinkOptions(GenerateLinkOptions.LinkType.MagicLink, "link@example.com"));
        using var scope = new AssertionScope();
        link!.ActionLink.Should().Be("https://example.com/verify?token=abc");
        this.server.VerifySingleReceivedRequest().WithPath("/admin/generate_link").WithExactJsonBody("type", "magiclink").WithExactJsonBody("email", "link@example.com").WithHeader("Authorization", $"Bearer {ServiceKey}");
    }

    [TestMethod]
    public async Task Update_ShouldPutTheAttributesToUserWithTheServiceKey_GivenAttributes()
    {
        this.server.StubJson(Request.Create().WithPath("/user").UsingPut(), """{ "id": "user-1", "email": "changed@example.com" }""");
#pragma warning disable CS0618 // pins the still-shipping obsolete member until it is removed in v9
        var user = await this.admin.Update(new UserAttributes { Email = "changed@example.com" });
#pragma warning restore CS0618
        using var scope = new AssertionScope();
        user!.Email.Should().Be("changed@example.com");
        this.server.VerifySingleReceivedRequest().WithPath("/user").WithMethod(HttpMethod.Put).WithExactJsonBody("email", "changed@example.com").WithHeader("Authorization", $"Bearer {ServiceKey}");
    }
}
