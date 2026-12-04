#region

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using Supabase.Gotrue.CreateOAuthClient;
using Supabase.Gotrue.Interfaces;
using static Gotrue.Tests.TestUtils;

#endregion

namespace Gotrue.Tests.Support;

/// <summary>
///     Base fixture for E2E tests of the signed-in user's OAuth server operations. Each test registers its own OAuth
///     client, starts its own authorization requests through the server's <c>/authorize</c> endpoint, and removes the
///     client afterwards, so runs share one stack and can repeat without a reset.
/// </summary>
public abstract class OAuthServerFixture : AuthClientFixture
{
    protected const string RedirectUri = "http://localhost:3000/callback";
    private const string CodeChallenge = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";

    private static readonly HttpClient Browser = new(new HttpClientHandler { AllowAutoRedirect = false });

    private readonly List<Guid> registeredClients = new();
    private IGotrueAdminClient<User> admin = null!;

    [TestInitialize]
    public void InitializeAdminClient() => this.admin = TestClients.AdminAgainstCliStack();

    [TestCleanup]
    public async Task RemoveRegisteredClients()
    {
        foreach (var clientId in this.registeredClients)
            await this.admin.DeleteOAuthClientAsync(clientId);
    }

    protected async Task<Guid> RegisterOAuthClient()
    {
        var registered = await this.admin.CreateOAuthClientAsync(NewOAuthClient.Confidential($"e2e-{RandomString(12)}", new[] { new Uri(RedirectUri) }));
        this.registeredClients.Add(registered.Client.ClientId);
        return registered.Client.ClientId;
    }

    protected async Task<string> StartAuthorization(Guid clientId, string state)
    {
        var query = $"client_id={clientId}&response_type=code&redirect_uri={Uri.EscapeDataString(RedirectUri)}&scope=openid%20email%20profile&state={state}&code_challenge={CodeChallenge}&code_challenge_method=s256";
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{TestClients.CliAuthUrl}/oauth/authorize?{query}");
        request.Headers.Add("apikey", TestClients.CliAnonKey);
        using var response = await Browser.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Found, "the OAuth server answers an authorization request with a redirect to the consent page");
        return HttpUtility.ParseQueryString(response.Headers.Location!.Query)["authorization_id"]!;
    }

    protected async Task ApproveNewAuthorization(Guid clientId, string state)
    {
        var authorizationId = await this.StartAuthorization(clientId, state);
        await this.Client.GetAuthorizationDetailsAsync(authorizationId);
        await this.Client.ApproveAuthorizationAsync(authorizationId);
    }
}
