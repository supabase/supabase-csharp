#region

using System;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using Supabase.Gotrue.Exceptions;
using Supabase.Gotrue.Interfaces;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using static Gotrue.Tests.Support.TestJwt;
using static Supabase.Gotrue.Exceptions.FailureHint.Reason;

#endregion

namespace Gotrue.Tests.Sessions;

/// <summary>
///     Pins how SetSession reads the access token it is handed: which tokens it accepts, how exp and iat become
///     the session lifetime, when an expired token is refreshed instead, and which tokens are refused before
///     any request is sent.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class SetSessionContractTests
{
    private const string RefreshTokenValue = "a-refresh-token";
    private const string RefreshedAccessToken = "refreshed-access-token";

    private MockGotrueServer server = null!;
    private IGotrueClient<User, Session> client = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        this.server = new MockGotrueServer();
        this.client = TestClients.Against(this.server);
        this.server.Given(Request.Create().WithPath("/user").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("""{"id":"user-123"}"""));
        this.server.Given(Request.Create().WithPath("/token").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json")
                .WithBody($$$"""{"access_token":"{{{RefreshedAccessToken}}}","refresh_token":"new-refresh-token","expires_in":3600,"token_type":"bearer","user":{"id":"user-123"}}"""));
    }

    [TestCleanup]
    public void TestCleanup() => this.server.Dispose();

    [TestMethod]
    [DataRow("4102444800", "4102441200", 3600)]
    [DataRow("\"4102444800\"", "4102441200", 3600)]
    [DataRow("\" +4102444800 \"", "4102441200", 3600)]
    [DataRow("4.1024448e9", "4102441200", 3600)]
    [DataRow("4102444800.4", "4102441200", 3600)]
    [DataRow("4102444800", "4102441200.5", 3600)]
    [DataRow("4102444800", "4102441201.5", 3598)]
    [DataRow("4102444800", "\"4102441200\"", 3600)]
    public async Task SetSession_ShouldTakeLifetimeFromExpAndIat_GivenUnexpiredToken(string exp, string iat, long expectedExpiresIn)
    {
        var session = await this.client.SetSession(Unsigned($$"""{"exp":{{exp}},"iat":{{iat}}}"""), RefreshTokenValue);
        using (new AssertionScope())
        {
            session.ExpiresIn.Should().Be(expectedExpiresIn, "NumericDate values may be numbers or numeric strings and round half to even to whole seconds");
            this.server.CountReceivedRequests("/token").Should().Be(0, "an unexpired token is installed as is");
        }
    }

    [TestMethod]
    public async Task SetSession_ShouldMeasureLifetimeFromMinValue_GivenNoIssuedAt()
    {
        var session = await this.client.SetSession(Unsigned($$"""{"exp":{{FarFuture}}}"""), RefreshTokenValue);
        session.ExpiresIn.Should().Be((long) (DateTimeOffset.FromUnixTimeSeconds(FarFuture).UtcDateTime - DateTime.MinValue).TotalSeconds,
            "a missing iat reads as DateTime.MinValue");
    }

    [TestMethod]
    [DataRow("1700000000")]
    [DataRow("1")]
    [DataRow("0")]
    [DataRow("-5")]
    [DataRow("\"-5\"")]
    [DataRow("0.4")]
    public async Task SetSession_ShouldRefresh_GivenExpiredToken(string exp)
    {
        var session = await this.client.SetSession(Unsigned($$"""{"exp":{{exp}}}"""), RefreshTokenValue);
        using (new AssertionScope())
        {
            session.AccessToken.Should().Be(RefreshedAccessToken, "an exp at or before the epoch reads as the epoch, which has passed");
            this.server.CountReceivedRequests("/token").Should().Be(1);
        }
    }

    [TestMethod]
    [DataRow("no exp")]
    [DataRow("encrypted")]
    public async Task SetSession_ShouldThrowNoSessionFound_GivenTokenWithoutExpiry(string scenario)
    {
        var token = scenario == "encrypted" ? Encrypted() : Unsigned("""{"sub":"user-123"}""");
        var setSession = () => this.client.SetSession(token, RefreshTokenValue);
        using (new AssertionScope())
        {
            (await setSession.Should().ThrowAsync<GotrueException>()).Which.Reason.Should().Be(NoSessionFound);
            this.server.CountReceivedRequests().Should().Be(0);
        }
    }

    [TestMethod]
    [DataRow("not-a-jwt")]
    [DataRow("a.b")]
    [DataRow("a.b.c")]
    [DataRow("a.b.c.d")]
    [DataRow("a.b.c.d.e.f")]
    [DataRow(".YQ.c2ln")]
    [DataRow("e30..c2ln")]
    [DataRow("e30.e30.c2ln=")]
    [DataRow("e30.e30.c2ln ")]
    [DataRow("e30+.e30.c2ln")]
    [DataRow("abcde.e30.c2ln")]
    [DataRow("e30.abcde.c2ln")]
    public async Task SetSession_ShouldThrowArgumentException_GivenUnreadableToken(string token)
    {
        var setSession = () => this.client.SetSession(token, RefreshTokenValue);
        using (new AssertionScope())
        {
            await setSession.Should().ThrowAsync<ArgumentException>("a token that cannot be decoded is refused before any request");
            this.server.CountReceivedRequests().Should().Be(0);
        }
    }

    [TestMethod]
    [DataRow("[]")]
    [DataRow("\"header\"")]
    [DataRow("{")]
    [DataRow("""{"alg":"RS256"}x""")]
    public async Task SetSession_ShouldThrowArgumentException_GivenUnreadableHeader(string header)
    {
        var setSession = () => this.client.SetSession(Unsigned($$"""{"exp":{{FarFuture}}}""", header), RefreshTokenValue);
        await setSession.Should().ThrowAsync<ArgumentException>("the header must be a JSON object");
    }

    [TestMethod]
    [DataRow("[]")]
    [DataRow("\"payload\"")]
    [DataRow("{")]
    [DataRow("""{"exp":4102444800}x""")]
    [DataRow("""{"exp":4102444800,}""")]
    [DataRow("""{"exp":4102444800/* comment */}""")]
    [DataRow("""{"exp":"soon"}""")]
    [DataRow("""{"exp":""}""")]
    [DataRow("""{"exp":"0x10"}""")]
    [DataRow("""{"exp":"NaN"}""")]
    [DataRow("""{"exp":null}""")]
    [DataRow("""{"exp":true}""")]
    [DataRow("""{"exp":{}}""")]
    [DataRow("""{"exp":[4102444800]}""")]
    [DataRow("""{"exp":1e20}""")]
    [DataRow("""{"exp":9223372036854775808}""")]
    [DataRow("""{"exp":"9223372036854775808"}""")]
    [DataRow("""{"exp":4102444800,"iat":null}""")]
    [DataRow("""{"exp":4102444800,"iat":"soon"}""")]
    [DataRow("""{"exp":4102444800,"nbf":"soon"}""")]
    [DataRow("""{"exp":4102444800,"nbf":null}""")]
    [DataRow("""{"exp":4102444800,"iss":1}""")]
    [DataRow("""{"exp":4102444800,"iss":{}}""")]
    [DataRow("""{"exp":4102444800,"jti":1}""")]
    [DataRow("""{"exp":4102444800,"sub":true}""")]
    [DataRow("""{"exp":4102444800,"sub":{}}""")]
    [DataRow("""{"exp":4102444800,"sub":["user-123"]}""")]
    [DataRow("""{"exp":4102444800,"aud":1}""")]
    [DataRow("""{"exp":4102444800,"aud":{}}""")]
    [DataRow("""{"exp":4102444800,"aud":["authenticated",1]}""")]
    [DataRow("""{"exp":4102444800,"aud":[["authenticated"]]}""")]
    public async Task SetSession_ShouldThrowArgumentException_GivenUnreadablePayload(string payload)
    {
        var setSession = () => this.client.SetSession(Unsigned(payload), RefreshTokenValue);
        using (new AssertionScope())
        {
            await setSession.Should().ThrowAsync<ArgumentException>("the payload must be a JSON object whose registered claims have their RFC 7519 types");
            this.server.CountReceivedRequests().Should().Be(0);
        }
    }

    [TestMethod]
    [DataRow("""{"exp":4102444800,"iss":null,"jti":null,"sub":null,"aud":null}""")]
    [DataRow("""{"exp":4102444800,"sub":123}""")]
    [DataRow("""{"exp":4102444800,"aud":"authenticated"}""")]
    [DataRow("""{"exp":4102444800,"aud":["authenticated",null]}""")]
    [DataRow("""{"exp":4102444800,"azp":{},"amr":5,"aal":null,"role":[1]}""")]
    [DataRow("""{"exp":4102444800,"nbf":1.5,"iat":"4102441200"}""")]
    [DataRow("""{"exp":1e18}""")]
    [DataRow("""{"exp":9223372036854775807}""")]
    [DataRow("""{"exp":1,"exp":4102444800}""")]
    [DataRow("""{"exp":4102444800,"s":"\u0000"}""")]
    public async Task SetSession_ShouldInstallToken_GivenLooselyTypedClaims(string payload)
    {
        var session = await this.client.SetSession(Unsigned(payload), RefreshTokenValue);
        using (new AssertionScope())
        {
            session.AccessToken.Should().NotBe(RefreshedAccessToken, "these claims are readable and the token has not expired");
            this.server.CountReceivedRequests("/user").Should().Be(1);
        }
    }

    [TestMethod]
    [DataRow("{}")]
    [DataRow("""{"alg":123,"kid":true}""")]
    [DataRow("""{"alg":"RS256"} """)]
    public async Task SetSession_ShouldInstallToken_GivenAnyHeaderObject(string header)
    {
        await this.client.SetSession(Unsigned($$"""{"exp":{{FarFuture}}}""", header), RefreshTokenValue);
        this.server.CountReceivedRequests("/user").Should().Be(1, "the header is not inspected beyond being a JSON object");
    }
}