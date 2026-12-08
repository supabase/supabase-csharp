#region

using System.Threading.Tasks;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using static Supabase.Gotrue.StatelessClient;

#endregion

namespace Gotrue.Tests.Stateless;

/// <summary>
///     Pins the apikey header contract for the stateless client: like the standalone admin client it is built
///     without the meta client's header wiring, so an authed request must still carry an <c>apikey</c> header
///     for new-format keys to be accepted (supabase-community/gotrue-csharp#119).
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class StatelessApiKeyHeaderContractTests
{
    private const string ServiceKey = "sb_secret_service_role_key";
    private const string UserId = "user-123";

    private MockGotrueServer server = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        this.server = new MockGotrueServer();
        this.server.Given(Request.Create().WithPath($"/admin/users/{UserId}").UsingDelete())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("{}"));
    }

    [TestCleanup]
    public void TestCleanup() => this.server.Dispose();

    [TestMethod]
    public async Task DeleteUser_ShouldSendApiKeyHeader_GivenNoApiKeyConfigured()
    {
        var options = new StatelessClientOptions { Url = this.server.Url };
        await new StatelessClient().DeleteUser(UserId, ServiceKey, options);
        this.server.VerifySingleReceivedRequest()
            .WithHeader("Authorization", $"Bearer {ServiceKey}")
            .WithHeader("apikey", ServiceKey);
    }

    [TestMethod]
    [DataRow("a.b")]
    [DataRow("a.b.c.d")]
    [DataRow("a.b.c.d.e.f")]
    [DataRow(".b.c")]
    [DataRow("a..c")]
    [DataRow("a+.b.c")]
    [DataRow("a/.b.c")]
    [DataRow("a.b.c=")]
    [DataRow("a..c..e")]
    [DataRow("a.b.c.d.")]
    public async Task DeleteUser_ShouldSendApiKeyHeader_GivenKeyThatIsNotJwtShaped(string serviceKey)
    {
        var options = new StatelessClientOptions { Url = this.server.Url };
        await new StatelessClient().DeleteUser(UserId, serviceKey, options);
        this.server.VerifySingleReceivedRequest().WithHeader("apikey", serviceKey);
    }

    [TestMethod]
    [DataRow("eyJhbGciOiJIUzI1NiJ9.eyJyb2xlIjoic2VydmljZV9yb2xlIn0.c2lnbmF0dXJl")]
    [DataRow("a.b.c")]
    [DataRow("a.b.")]
    [DataRow("a-_.b-_.c-_")]
    [DataRow("a.b.c.d.e")]
    [DataRow("a..c.d.e")]
    public async Task DeleteUser_ShouldOmitApiKeyHeader_GivenJwtShapedKey(string serviceKey)
    {
        var options = new StatelessClientOptions { Url = this.server.Url };
        await new StatelessClient().DeleteUser(UserId, serviceKey, options);
        this.server.VerifySingleReceivedRequest().WithoutHeader("apikey");
    }
}
