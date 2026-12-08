#region

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using Supabase.Gotrue.Exceptions;
using Supabase.Gotrue.Interfaces;
using Supabase.Gotrue.Mfa;
using static Gotrue.Tests.Support.TestJwt;
using static Supabase.Gotrue.Exceptions.FailureHint.Reason;

#endregion

namespace Gotrue.Tests.Mfa;

/// <summary>
///     Pins how GetAuthenticatorAssuranceLevel reads the current session's access token: the aal claim becomes
///     the current level, verified factors raise the next level, and the amr claim lists the methods used.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class AuthenticatorAssuranceLevelTests
{
    private readonly IGotrueClient<User, Session> client = new Client(new ClientOptions { AutoRefreshToken = false });

    [TestMethod]
    [DataRow("\"aal1\"", AuthenticatorAssuranceLevel.aal1)]
    [DataRow("\"aal2\"", AuthenticatorAssuranceLevel.aal2)]
    [DataRow("1", AuthenticatorAssuranceLevel.aal2)]
    [DataRow("\"1\"", AuthenticatorAssuranceLevel.aal2)]
    [DataRow("\"aal3\"", null)]
    [DataRow("\"AAL1\"", null)]
    [DataRow("true", null)]
    [DataRow("[\"aal1\"]", null)]
    [DataRow("{\"level\":\"aal1\"}", null)]
    public async Task GetAuthenticatorAssuranceLevel_ShouldReadCurrentLevelFromAalClaim(string aal, AuthenticatorAssuranceLevel? expected)
    {
        this.LoadSession($$"""{"exp":{{FarFuture}},"aal":{{aal}}}""");
        var response = await this.client.GetAuthenticatorAssuranceLevel();
        response!.CurrentLevel.Should().Be(expected, "the claim's text is parsed case-sensitively as an AuthenticatorAssuranceLevel name or value");
    }

    [TestMethod]
    public async Task GetAuthenticatorAssuranceLevel_ShouldReturnNullCurrentLevel_GivenNoAalClaim()
    {
        this.LoadSession($$"""{"exp":{{FarFuture}}}""");
        var response = await this.client.GetAuthenticatorAssuranceLevel();
        using (new AssertionScope())
        {
            response!.CurrentLevel.Should().BeNull();
            response.NextLevel.Should().BeNull("there are no verified factors");
        }
    }

    [TestMethod]
    public async Task GetAuthenticatorAssuranceLevel_ShouldRaiseNextLevel_GivenVerifiedFactor()
    {
        this.LoadSession($$"""{"exp":{{FarFuture}},"aal":"aal1"}""", new Factor { Id = "factor-1", FactorType = "totp", Status = "verified" });
        var response = await this.client.GetAuthenticatorAssuranceLevel();
        response!.NextLevel.Should().Be(AuthenticatorAssuranceLevel.aal2);
    }

    [TestMethod]
    public async Task GetAuthenticatorAssuranceLevel_ShouldListAuthenticationMethods_GivenAmrObjects()
    {
        this.LoadSession($$"""{"exp":{{FarFuture}},"amr":[{"method":"password","timestamp":1700000000},{ "method" : "totp", "timestamp" : 1700000100 }]}""");
        var response = await this.client.GetAuthenticatorAssuranceLevel();
        response!.CurrentAuthenticationMethods.Should().BeEquivalentTo(new[]
        {
            new AmrEntry { Method = "password", Timestamp = 1700000000 },
            new AmrEntry { Method = "totp", Timestamp = 1700000100 },
        }, options => options.WithStrictOrdering());
    }

    [TestMethod]
    [DataRow("""{"exp":4102444800}""")]
    [DataRow("""{"exp":4102444800,"amr":[]}""")]
    [DataRow("""{"exp":4102444800,"amr":{"method":"password"}}""")]
    public async Task GetAuthenticatorAssuranceLevel_ShouldListNoAuthenticationMethods_GivenNoAmrArray(string payload)
    {
        this.LoadSession(payload);
        var response = await this.client.GetAuthenticatorAssuranceLevel();
        response!.CurrentAuthenticationMethods.Should().BeEmpty("only an amr array or string lists methods");
    }

    [TestMethod]
    public async Task GetAuthenticatorAssuranceLevel_ShouldTreatNullClaimsAsAbsent()
    {
        this.LoadSession($$"""{"exp":{{FarFuture}},"aal":null,"amr":null}""");
        var response = await this.client.GetAuthenticatorAssuranceLevel();
        using (new AssertionScope())
        {
            response!.CurrentLevel.Should().BeNull("a null aal names no level; System.IdentityModel threw NullReferenceException here");
            response.CurrentAuthenticationMethods.Should().BeEmpty("a null amr lists no methods; System.IdentityModel threw NullReferenceException here");
        }
    }

    [TestMethod]
    public async Task GetAuthenticatorAssuranceLevel_ShouldListNullMethod_GivenNullAmrEntry()
    {
        this.LoadSession($$"""{"exp":{{FarFuture}},"amr":[null]}""");
        var response = await this.client.GetAuthenticatorAssuranceLevel();
        response!.CurrentAuthenticationMethods.Should().ContainSingle().Which.Should().BeNull("a JSON null entry reads as a null AmrEntry");
    }

    [TestMethod]
    [DataRow("\"password\"")]
    [DataRow("[\"password\"]")]
    [DataRow("[1]")]
    public async Task GetAuthenticatorAssuranceLevel_ShouldThrowJsonException_GivenAmrEntryThatIsNotAnObject(string amr)
    {
        this.LoadSession($$"""{"exp":{{FarFuture}},"amr":{{amr}}}""");
        var getLevel = () => this.client.GetAuthenticatorAssuranceLevel();
        await getLevel.Should().ThrowAsync<JsonException>("each amr entry is read as an AmrEntry object");
    }

    [TestMethod]
    [DataRow("no exp")]
    [DataRow("encrypted")]
    public async Task GetAuthenticatorAssuranceLevel_ShouldThrowNoSessionFound_GivenTokenWithoutExpiry(string scenario)
    {
        this.LoadSessionWithToken(scenario == "encrypted" ? Encrypted() : Unsigned("""{"aal":"aal1"}"""));
        var getLevel = () => this.client.GetAuthenticatorAssuranceLevel();
        (await getLevel.Should().ThrowAsync<GotrueException>()).Which.Reason.Should().Be(NoSessionFound);
    }

    [TestMethod]
    [DataRow("not-a-jwt")]
    [DataRow("e30.W10.c2ln")]
    public async Task GetAuthenticatorAssuranceLevel_ShouldThrowArgumentException_GivenUnreadableToken(string token)
    {
        this.LoadSessionWithToken(token);
        var getLevel = () => this.client.GetAuthenticatorAssuranceLevel();
        await getLevel.Should().ThrowAsync<ArgumentException>();
    }

    private void LoadSession(string payload, params Factor[] factors) => this.LoadSessionWithToken(Unsigned(payload), factors);

    private void LoadSessionWithToken(string accessToken, params Factor[] factors)
    {
        var persistence = SessionPersistenceSubstitute.Tracking();
        persistence.SaveSession(new Session
        {
            AccessToken = accessToken,
            RefreshToken = "a-refresh-token",
            ExpiresIn = 3600,
            User = new User { Id = "user-123", Factors = new List<Factor>(factors) },
        });
        this.client.SetPersistence(persistence);
        this.client.LoadSession();
    }
}