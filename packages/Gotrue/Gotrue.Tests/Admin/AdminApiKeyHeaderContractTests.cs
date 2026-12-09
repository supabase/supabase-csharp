#region

using System.Collections.Generic;
using System.Threading.Tasks;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using static Gotrue.Tests.TestUtils;

#endregion

namespace Gotrue.Tests.Admin;

/// <summary>
///     Pins which headers carry the key of an <see cref="AdminClient" />. The API gateway reads a new-format key
///     (sb_publishable_/sb_secret_) from <c>apikey</c> and ignores it as a bearer token, so that key replaces any
///     configured <c>apikey</c> and no <c>Authorization</c> is sent. Any other key stays the bearer token, next to
///     the configured <c>apikey</c> (supabase-community/gotrue-csharp#119).
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class AdminApiKeyHeaderContractTests
{
    private const string SecretKey = "sb_secret_service_role_key";
    private const string ServiceKey = "unrecognized-opaque-key";
    private const string UserId = "user-123";

    private static readonly string LegacyServiceRoleKey = GenerateServiceRoleToken("a-jwt-secret-of-at-least-32-characters");

    // JWT-shaped test token; no valid signature needed.
    private const string UserToken =
        "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9." +
        "eyJzdWIiOiJ1c2VyLTEyMyIsInJvbGUiOiJhdXRoZW50aWNhdGVkIiwiZXhwIjoyMDAwMDAwMDAwfQ." +
        "not-a-real-signature";

    private MockGotrueServer server = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        this.server = new MockGotrueServer();
        this.server.Given(Request.Create().WithPath($"/admin/users/{UserId}").UsingDelete())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("{}"));
        this.server.Given(Request.Create().WithPath("/user").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("{}"));
    }

    [TestCleanup]
    public void TestCleanup() => this.server.Dispose();

    [TestMethod]
    [DataRow(SecretKey)]
    [DataRow("sb_publishable_key")]
    public async Task DeleteUser_ShouldSendTheKeyAsApiKeyOnly_GivenNewFormatKey(string key)
    {
        var admin = new AdminClient(key, new ClientOptions { Url = this.server.Url });
        await admin.DeleteUserAsync(UserId);
        this.server.VerifySingleReceivedRequest()
            .WithHeader("apikey", key)
            .WithoutHeader("Authorization");
    }

    [TestMethod]
    [DataRow("apikey")]
    [DataRow("apiKey")]
    public async Task DeleteUser_ShouldReplaceTheConfiguredCredentials_GivenSecretKey(string configuredName)
    {
        var admin = new AdminClient(SecretKey, new ClientOptions
        {
            Url = this.server.Url,
            Headers = new Dictionary<string, string> { [configuredName] = "project-anon-key", ["Authorization"] = $"Bearer {UserToken}" },
        });
        await admin.DeleteUserAsync(UserId);
        this.server.VerifySingleReceivedRequest()
            .WithHeader("apikey", SecretKey)
            .WithoutHeader("Authorization");
    }

    [TestMethod]
    public async Task DeleteUser_ShouldSendApiKeyHeader_GivenNoApiKeyConfigured()
    {
        var admin = new AdminClient(ServiceKey, new ClientOptions { Url = this.server.Url });
        await admin.DeleteUserAsync(UserId);
        this.server.VerifySingleReceivedRequest()
            .WithHeader("Authorization", $"Bearer {ServiceKey}")
            .WithHeader("apikey", ServiceKey);
    }

    [TestMethod]
    public async Task DeleteUser_ShouldPreserveConfiguredApiKey_GivenLegacyServiceRoleKey()
    {
        var admin = new AdminClient(LegacyServiceRoleKey, new ClientOptions
        {
            Url = this.server.Url,
            Headers = new Dictionary<string, string> { ["apikey"] = "project-anon-key" },
        });
        await admin.DeleteUserAsync(UserId);
        this.server.VerifySingleReceivedRequest()
            .WithHeader("Authorization", $"Bearer {LegacyServiceRoleKey}")
            .WithHeader("apikey", "project-anon-key");
    }

    [TestMethod]
    public async Task DeleteUser_ShouldNotDuplicateApiKey_GivenMetaStyleCasing()
    {
        // The meta client stores the project key as "apiKey" (capital K); the guard must match it
        // case-insensitively, otherwise a second lowercase "apikey" is appended and the gateway sees two.
        var admin = new AdminClient(ServiceKey, new ClientOptions
        {
            Url = this.server.Url,
            Headers = new Dictionary<string, string> { ["apiKey"] = "project-anon-key" },
        });
        await admin.DeleteUserAsync(UserId);
        this.server.VerifySingleReceivedRequest().WithHeader("apiKey", "project-anon-key");
    }

    [TestMethod]
    public async Task GetUser_ShouldNotSendUserTokenAsApiKey_GivenNoApiKeyConfigured()
    {
        // Copying a user token into apikey caused a 401 (#424).
        var admin = new AdminClient(ServiceKey, new ClientOptions { Url = this.server.Url });
        await admin.GetUserAsync(UserToken);
        this.server.VerifySingleReceivedRequest()
            .WithHeader("Authorization", $"Bearer {UserToken}")
            .WithoutHeader("apikey");
    }
}
