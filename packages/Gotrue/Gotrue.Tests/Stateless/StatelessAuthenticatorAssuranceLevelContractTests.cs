#region

using System;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using Supabase.Gotrue.Mfa;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using static Gotrue.Tests.Support.TestJwt;
using static Supabase.Gotrue.StatelessClient;

#endregion

namespace Gotrue.Tests.Stateless;

/// <summary>
///     Pins how the stateless client's GetAuthenticatorAssuranceLevel reads the token it is handed, after
///     fetching the user: the aal and amr claims, verified factors, and the tokens it refuses.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class StatelessAuthenticatorAssuranceLevelContractTests
{
    private MockGotrueServer server = null!;
    private StatelessClientOptions options = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        this.server = new MockGotrueServer();
        this.options = new StatelessClientOptions { Url = this.server.Url };
        this.server.Given(Request.Create().WithPath("/user").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json")
                .WithBody("""{"id":"user-123","factors":[{"id":"factor-1","factor_type":"totp","status":"verified"}]}"""));
    }

    [TestCleanup]
    public void TestCleanup() => this.server.Dispose();

    [TestMethod]
    public async Task GetAuthenticatorAssuranceLevel_ShouldReadAalAndAmrClaims()
    {
        var token = Unsigned($$"""{"exp":{{FarFuture}},"aal":"aal1","amr":[{"method":"password","timestamp":1700000000}]}""");
        var response = await new StatelessClient().GetAuthenticatorAssuranceLevel(token, this.options);
        using (new AssertionScope())
        {
            response!.CurrentLevel.Should().Be(AuthenticatorAssuranceLevel.aal1);
            response.NextLevel.Should().Be(AuthenticatorAssuranceLevel.aal2, "the user has a verified factor");
            response.CurrentAuthenticationMethods.Should().BeEquivalentTo(new[] { new AmrEntry { Method = "password", Timestamp = 1700000000 } });
        }
    }

    [TestMethod]
    [DataRow("no exp")]
    [DataRow("encrypted")]
    public async Task GetAuthenticatorAssuranceLevel_ShouldThrow_GivenTokenWithoutExpiry(string scenario)
    {
        var token = scenario == "encrypted" ? Encrypted() : Unsigned("""{"aal":"aal1"}""");
        var getLevel = () => new StatelessClient().GetAuthenticatorAssuranceLevel(token, this.options);
        await getLevel.Should().ThrowExactlyAsync<Exception>().WithMessage("`accessToken`'s payload was of an unknown structure.");
    }

    [TestMethod]
    [DataRow("not-a-jwt")]
    [DataRow("e30.W10.c2ln")]
    public async Task GetAuthenticatorAssuranceLevel_ShouldThrowArgumentException_GivenUnreadableToken(string token)
    {
        var getLevel = () => new StatelessClient().GetAuthenticatorAssuranceLevel(token, this.options);
        using (new AssertionScope())
        {
            await getLevel.Should().ThrowAsync<ArgumentException>();
            this.server.CountReceivedRequests("/user").Should().Be(1, "the user is fetched before the token is decoded");
        }
    }
}