#region

using System.Net.Http;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using WireMock.RequestBuilders;
using static Supabase.Gotrue.StatelessClient;
using StatelessClient = Supabase.Gotrue.StatelessClient;

#endregion

namespace Gotrue.Tests.Stateless;

/// <summary>
///     The stateless client's admin operations send the request their endpoint expects with the service role token and
///     return what the server answered.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class StatelessAdminContractTests
{
    private const string ServiceKey = "sb_secret_service_role_key";
    private const string UserJson = """{ "id": "user-1", "email": "managed@example.com" }""";

    private MockGotrueServer server = null!;
    private StatelessClientOptions options = null!;
    private StatelessClient client = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        this.server = new MockGotrueServer();
        this.options = new StatelessClientOptions { Url = this.server.Url };
        this.client = new StatelessClient();
    }

    [TestCleanup]
    public void TestCleanup() => this.server.Dispose();

    [TestMethod]
    public async Task InviteUserByEmail_ShouldPostTheEmailToInvite_GivenAnEmail()
    {
        this.server.StubJson(Request.Create().WithPath("/invite").UsingPost(), "{}");
        (await this.client.InviteUserByEmail("invited@example.com", ServiceKey, this.options)).Should().BeTrue();
        this.server.VerifySingleReceivedRequest().WithPath("/invite").WithExactJsonBody("email", "invited@example.com").WithHeader("Authorization", $"Bearer {ServiceKey}");
    }

    [TestMethod]
    public async Task ListUsers_ShouldGetAdminUsersWithThePaging_GivenPageAndPerPage()
    {
        this.server.StubJson(Request.Create().WithPath("/admin/users").UsingGet(), $$"""{ "users": [ {{UserJson}} ] }""");
        var users = await this.client.ListUsersAsync(ServiceKey, this.options, page: 2, perPage: 5);
        using var scope = new AssertionScope();
        users!.Users.Should().ContainSingle().Which.Id.Should().Be("user-1");
        this.server.VerifySingleReceivedRequest().WithPath("/admin/users").WithQueryParam("page", "2").WithQueryParam("per_page", "5").WithHeader("Authorization", $"Bearer {ServiceKey}");
    }

    [TestMethod]
    public async Task GetUserById_ShouldGetTheAdminUser_GivenAUserId()
    {
        this.server.StubJson(Request.Create().WithPath("/admin/users/user-1").UsingGet(), UserJson);
        var user = await this.client.GetUserByIdAsync(ServiceKey, this.options, "user-1");
        using var scope = new AssertionScope();
        user!.Email.Should().Be("managed@example.com");
        this.server.VerifySingleReceivedRequest().WithPath("/admin/users/user-1").WithHeader("Authorization", $"Bearer {ServiceKey}");
    }

    [TestMethod]
    public async Task GetUser_ShouldGetUserWithTheToken_GivenAToken()
    {
        this.server.StubJson(Request.Create().WithPath("/user").UsingGet(), UserJson);
        var user = await this.client.GetUser(ServiceKey, this.options);
        using var scope = new AssertionScope();
        user!.Id.Should().Be("user-1");
        this.server.VerifySingleReceivedRequest().WithPath("/user").WithHeader("Authorization", $"Bearer {ServiceKey}");
    }

    [TestMethod]
    public async Task CreateUser_ShouldPostTheEmailAndPasswordToAdminUsers_GivenCredentials()
    {
        this.server.StubJson(Request.Create().WithPath("/admin/users").UsingPost(), UserJson);
        var user = await this.client.CreateUserAsync(ServiceKey, this.options, "managed@example.com", "a-password");
        using var scope = new AssertionScope();
        user!.Id.Should().Be("user-1");
        this.server.VerifySingleReceivedRequest().WithPath("/admin/users").WithExactJsonBody("email", "managed@example.com").WithExactJsonBody("password", "a-password");
    }

    [TestMethod]
    public async Task UpdateUserById_ShouldPutTheAttributesToTheAdminUser_GivenAUserId()
    {
        this.server.StubJson(Request.Create().WithPath("/admin/users/user-1").UsingPut(), UserJson);
        var user = await this.client.UpdateUserByIdAsync(ServiceKey, this.options, "user-1", new AdminUserAttributes { Email = "managed@example.com" });
        using var scope = new AssertionScope();
        user!.Id.Should().Be("user-1");
        this.server.VerifySingleReceivedRequest().WithPath("/admin/users/user-1").WithMethod(HttpMethod.Put).WithExactJsonBody("email", "managed@example.com");
    }
}
