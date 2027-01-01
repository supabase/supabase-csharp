using System.Linq;
using System.Net;
using System.Threading.Tasks;
using AspNetCore.Authentication.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.AspNetCore.Authentication;

namespace AspNetCore.Authentication.Tests.TokenValidation;

/// <summary>
/// The Auth server check over real HTTP, against a server that redirects <c>/user</c> to a page that answers 200.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class RedirectedVerificationTests
{
    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldRejectAForgedToken_GivenTheAuthServerRedirects()
    {
        await using var project = await FakeSupabaseProject.StartAsync();
        await using var server = await StartRedirectingServerAsync();
        await using var api = await TestApi.StartAsync(null, authentication => authentication.AddSupabaseJwtBearer(options =>
        {
            options.Url = server.Urls.Single();
            options.PublishableKey = FakeSupabaseProject.PublishableKey;
        }, jwtBearer => jwtBearer.Configuration = new OpenIdConnectConfiguration { Issuer = FakeSupabaseProject.Issuer }));
        var forged = project.ForgeToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret));
        var response = await api.GetAsync("/user", forged);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "a redirect drops the token, so the page it leads to verified nothing");
    }

    private static async Task<WebApplication> StartRedirectingServerAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var server = builder.Build();
        server.MapGet("/auth/v1/user", () => Results.Redirect("/login"));
        server.MapGet("/login", () => "Sign in");
        await server.StartAsync();
        return server;
    }
}
