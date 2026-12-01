#region

using System.Net.Http;
using System.Threading.Tasks;
using FluentAssertions;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using Supabase.Gotrue.Exceptions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using static Supabase.Gotrue.StatelessClient;

#endregion

namespace Gotrue.Tests.Stateless;

/// <summary>
///     Refreshing with only a refresh token posts the <c>refresh_token</c> grant without an Authorization header.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class StatelessRefreshTokenTests
{
    private MockGotrueServer server = null!;
    private StatelessClientOptions options = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        this.server = new MockGotrueServer();
        this.options = new StatelessClientOptions { Url = this.server.Url };
    }

    [TestCleanup]
    public void TestCleanup() => this.server.Dispose();

    [TestMethod]
    public async Task RefreshToken_ShouldPostTheGrantWithoutAuthorization()
    {
        this.RespondWith(200, "{}");
        await new StatelessClient().RefreshToken("a-refresh-token", this.options);
        this.server.VerifySingleReceivedRequest()
            .WithMethod(HttpMethod.Post)
            .WithPath("/token")
            .WithQueryParam("grant_type", "refresh_token")
            .WithoutHeader("Authorization")
            .WithExactJsonBody("refresh_token", "a-refresh-token");
    }

    [TestMethod]
    public async Task RefreshToken_ShouldThrow_GivenTheServerRejectsTheToken()
    {
        this.RespondWith(400, """{"code":400,"error_code":"refresh_token_not_found","msg":"Invalid Refresh Token: Refresh Token Not Found"}""");
        var refresh = () => new StatelessClient().RefreshToken("a-refresh-token", this.options);
        await refresh.Should().ThrowAsync<GotrueException>();
    }

    private void RespondWith(int statusCode, string body) =>
        this.server.Given(Request.Create().WithPath("/token").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(statusCode).WithHeader("Content-Type", "application/json").WithBody(body));
}
