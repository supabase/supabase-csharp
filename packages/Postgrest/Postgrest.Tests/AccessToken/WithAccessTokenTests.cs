using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest;
using Supabase.Postgrest.Interfaces;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.AccessToken;

/// <summary>
///     Clients derived with <see cref="Client.WithAccessToken(string)" /> against the local stack, on a table whose Row
///     Level Security lets each user see only their own rows: the derived client acts as the token's user, and neither
///     the client it came from nor another user's client sees that user's rows.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class WithAccessTokenTests
{
    private static readonly HttpClient Auth = new();

    private readonly List<(IPostgrestClient Owner, string Body)> written = [];
    private Client client = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.client = LocalStack.Client();
        this.client.GetHeaders = () => new Dictionary<string, string> { { "apikey", LocalStack.AnonKey } };
    }

    [TestCleanup]
    public async Task TearDown()
    {
        foreach (var (owner, body) in this.written)
            await owner.Table<PrivateNote>().Filter(x => x.Body, Operator.Equals, body).Delete();
    }

    [TestMethod]
    public async Task Get_ShouldReadTheRowsOfTheTokensUser()
    {
        var asUser = this.client.WithAccessToken(await SignUpAnonymously());
        var body = await this.WriteNote(asUser);
        (await asUser.Table<PrivateNote>().Filter(x => x.Body, Operator.Equals, body).Get()).Models
            .Should().ContainSingle("Row Level Security lets the token's user read the row they wrote");
    }

    [TestMethod]
    public async Task Get_ShouldReadTheRowsOfTheUser_GivenTheTokenComesFromACallback()
    {
        var accessToken = await SignUpAnonymously();
        var asUser = this.client.WithAccessToken(_ => Task.FromResult<string?>(accessToken));
        var body = await this.WriteNote(asUser);
        (await asUser.Table<PrivateNote>().Filter(x => x.Body, Operator.Equals, body).Get()).Models
            .Should().ContainSingle("the callback's token reaches PostgREST on every request");
    }

    [TestMethod]
    public async Task Get_ShouldNotReadTheUsersRows_GivenTheClientTheUsersClientCameFrom()
    {
        var body = await this.WriteNote(this.client.WithAccessToken(await SignUpAnonymously()));
        (await this.client.Table<PrivateNote>().Filter(x => x.Body, Operator.Equals, body).Get()).Models
            .Should().BeEmpty("the original client still sends the API key's anon role, which the policy shows no rows");
    }

    [TestMethod]
    public async Task Get_ShouldNotReadTheUsersRows_GivenAnotherUsersToken()
    {
        var body = await this.WriteNote(this.client.WithAccessToken(await SignUpAnonymously()));
        var asAnotherUser = this.client.WithAccessToken(await SignUpAnonymously());
        (await asAnotherUser.Table<PrivateNote>().Filter(x => x.Body, Operator.Equals, body).Get()).Models
            .Should().BeEmpty("the policy shows each user only their own rows");
    }

    private async Task<string> WriteNote(IPostgrestClient owner)
    {
        var body = $"note-{Guid.NewGuid():N}";
        await owner.Table<PrivateNote>().Insert(new PrivateNote { Body = body });
        this.written.Add((owner, body));
        return body;
    }

    private static async Task<string> SignUpAnonymously()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, LocalStack.RestUrl.Replace("/rest/v1", "/auth/v1/signup"));
        request.Headers.Add("apikey", LocalStack.AnonKey);
        request.Content = JsonContent.Create(new { });
        using var response = await Auth.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using var session = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return session.RootElement.GetProperty("access_token").GetString()!;
    }
}
