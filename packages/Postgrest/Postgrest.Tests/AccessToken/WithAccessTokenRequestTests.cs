using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Supabase.Postgrest;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Postgrest.Tests.AccessToken;

/// <summary>
///     The requests a client derived with <see cref="Client.WithAccessToken(string)" /> sends: the token as
///     <c>Authorization: Bearer</c> with the API key still on <c>apikey</c>, the client it came from keeping its own
///     Authorization, a callback's null token leaving the Authorization unchanged, and a failing callback failing the
///     request before anything is sent.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class WithAccessTokenRequestTests
{
    private const string ApiKey = "project-key";
    private const string ApiKeyBearer = "Bearer project-key";
    private const string UserToken = "user-token";
    private const string UserBearer = "Bearer user-token";

    private WireMockServer server = null!;
    private Client client = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.server.Given(Request.Create().UsingAnyMethod())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("[]"));
        this.client = new Client(this.server.Url!)
        {
            GetHeaders = () => new Dictionary<string, string> { { "apikey", ApiKey }, { "Authorization", ApiKeyBearer } }
        };
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    public async Task Get_ShouldSendTheTokenAsBearer()
    {
        await this.client.WithAccessToken(UserToken).Table<Todo>().Get();
        this.SingleHeader("Authorization").Should().Be(UserBearer, "the token replaces the authorization credential (RFC 6750, section 2.1)");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheRetrievedTokenAsBearer()
    {
        await this.client.WithAccessToken(_ => Task.FromResult<string?>(UserToken)).Table<Todo>().Get();
        this.SingleHeader("Authorization").Should().Be(UserBearer);
    }

    [TestMethod]
    public async Task Get_ShouldKeepSendingTheApiKey()
    {
        await this.client.WithAccessToken(UserToken).Table<Todo>().Get();
        this.SingleHeader("apikey").Should().Be(ApiKey, "the project API key keeps travelling with the request");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheOriginalAuthorization_GivenAClientWasDerivedFromIt()
    {
        this.client.WithAccessToken(UserToken);
        await this.client.Table<Todo>().Get();
        this.SingleHeader("Authorization").Should().Be(ApiKeyBearer, "attaching a token never changes the client it was derived from");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheOriginalAuthorization_GivenTheCallbackReturnsNull()
    {
        await this.client.WithAccessToken(_ => Task.FromResult<string?>(null)).Table<Todo>().Get();
        this.SingleHeader("Authorization").Should().Be(ApiKeyBearer, "a null token leaves the Authorization the client would send without it");
    }

    [TestMethod]
    public async Task Get_ShouldFailWithoutSending_GivenTheCallbackThrows()
    {
        var act = () => this.client.WithAccessToken(_ => throw new InvalidOperationException("no session")).Table<Todo>().Get();
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("no session");
        this.server.LogEntries.Should().BeEmpty("a failing callback fails the request instead of sending it with a lower-privilege role");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheRetrievedToken_GivenAFixedTokenWasAttachedFirst()
    {
        await this.client.WithAccessToken("first-token").WithAccessToken(_ => Task.FromResult<string?>(UserToken)).Table<Todo>().Get();
        this.SingleHeader("Authorization").Should().Be(UserBearer, "the token attached last is the one the client sends");
    }

    [TestMethod]
    public async Task Get_ShouldSendTheFixedToken_GivenACallbackWasAttachedFirst()
    {
        await this.client.WithAccessToken(_ => Task.FromResult<string?>("first-token")).WithAccessToken(UserToken).Table<Todo>().Get();
        this.SingleHeader("Authorization").Should().Be(UserBearer, "the token attached last is the one the client sends");
    }

    private string SingleHeader(string name) =>
        this.server.LogEntries.Single().RequestMessage!.Headers![name].Single();
}
