using System;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using AspNetCore.Authentication.Tests.Support;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.AspNetCore.Authentication;
using Supabase.Extensions.DependencyInjection;

namespace AspNetCore.Authentication.Tests.UserClient;

/// <summary>
/// <c>AddSupabaseUserClient</c> against a fake project: which token and key each Database, Storage and Edge Functions
/// request carries when an API calls Supabase as the request's user.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class SupabaseUserClientTests
{
    private const string OtherScheme = "Other";
    private const string OtherPublishableKey = "sb_publishable_other";

    private FakeSupabaseProject project = null!;

    [TestInitialize]
    public async Task StartProject() => this.project = await FakeSupabaseProject.StartAsync();

    [TestCleanup]
    public async Task StopProject() => await this.project.DisposeAsync();

    [TestMethod]
    [DataRow("table", "/rest/v1/private_notes")]
    [DataRow("named-table", "/rest/v1/private_notes")]
    [DataRow("postgrest", "/rest/v1/private_notes")]
    [DataRow("rpc", "/rest/v1/rpc/echo")]
    [DataRow("typed-rpc", "/rest/v1/rpc/echo")]
    [DataRow("storage", "/storage/v1/bucket")]
    [DataRow("functions", "/functions/v1/echo")]
    public async Task AddSupabaseUserClient_ShouldSendTheUsersToken_GivenTheSchemeValidatedIt(string call, string path)
    {
        await using var api = await this.StartApiAsync(services => services.AddSupabaseUserClient());
        var token = this.project.IssueToken();
        (await api.GetAsync($"/as-user/{call}", token)).StatusCode.Should().Be(HttpStatusCode.OK);
        this.LastRequest().Should().BeEquivalentTo(new { Path = path, Authorization = $"Bearer {token}", ApiKey = FakeSupabaseProject.PublishableKey });
    }

    [TestMethod]
    public async Task AddSupabaseUserClient_ShouldSendTheUsersToken_GivenTheAuthServerVerifiedIt()
    {
        await using var api = await this.StartApiAsync(services => services.AddSupabaseUserClient());
        var token = this.project.IssueToken(SigningKey.LegacyJwtSecret(FakeSupabaseProject.LegacyJwtSecret));
        await api.GetAsync("/as-user/table", token);
        this.LastRequest().Authorization.Should().Be($"Bearer {token}", "a token the Auth server verified is the request's user too");
    }

    [TestMethod]
    public async Task AddSupabaseUserClient_ShouldSendTheUsersToken_GivenTheCallerTurnedSaveTokenOff()
    {
        await using var api = await TestApi.StartAsync(this.project,
            authentication => authentication.AddSupabaseJwtBearer(UseTheProject, jwtBearer => jwtBearer.SaveToken = false),
            addServices: services => services.AddSupabaseUserClient());
        var token = this.project.IssueToken();
        await api.GetAsync("/as-user/table", token);
        this.LastRequest().Authorization.Should().Be($"Bearer {token}", "the user client needs the token the scheme validated");
    }

    [TestMethod]
    public async Task AddSupabaseUserClient_ShouldSendThePublishableKeyOnly_GivenNoToken()
    {
        await using var api = await this.StartApiAsync(services => services.AddSupabaseUserClient());
        await api.GetAsync("/as-user/table", null);
        this.LastRequest().Should().BeEquivalentTo(new { Authorization = $"Bearer {FakeSupabaseProject.PublishableKey}", ApiKey = FakeSupabaseProject.PublishableKey },
            "a request without a user calls Supabase as the anon role");
    }

    [TestMethod]
    public async Task AddSupabaseUserClient_ShouldNotSendTheToken_GivenTheSchemeRejectedIt()
    {
        await using var api = await this.StartApiAsync(services => services.AddSupabaseUserClient());
        var expired = this.project.IssueToken(token =>
        {
            token.IssuedAt = DateTime.UtcNow.AddHours(-2);
            token.NotBefore = DateTime.UtcNow.AddHours(-2);
            token.Expires = DateTime.UtcNow.AddHours(-1);
        });
        await api.GetAsync("/as-user/table", expired);
        this.LastRequest().Authorization.Should().Be($"Bearer {FakeSupabaseProject.PublishableKey}");
    }

    [TestMethod]
    public async Task AddSupabaseUserClient_ShouldUseTheNamedScheme_GivenItsName()
    {
        await using var api = await TestApi.StartAsync(this.project,
            authentication => authentication.AddSupabaseJwtBearer(OtherScheme, options =>
            {
                options.Url = FakeSupabaseProject.Url;
                options.PublishableKey = OtherPublishableKey;
            }),
            addServices: services => services.AddSupabaseUserClient(OtherScheme));
        var token = this.project.IssueToken();
        await api.GetAsync("/as-user/table", token);
        this.LastRequest().Should().BeEquivalentTo(new { Authorization = $"Bearer {token}", ApiKey = OtherPublishableKey });
    }

    [TestMethod]
    public async Task AddSupabaseUserClient_ShouldApplyTheOptions_GivenConfigureOptions()
    {
        await using var api = await this.StartApiAsync(services => services.AddSupabaseUserClient(configureOptions: options => options.Headers["X-Test"] = "configured"));
        await api.GetAsync("/as-user/table", this.project.IssueToken());
        this.LastRequest().TestHeader.Should().Be("configured");
    }

    [TestMethod]
    public async Task AddSupabaseUserClient_ShouldKeepEachClientsOwnKey_GivenTheSecretKeyClientIsRegisteredToo()
    {
        await using var api = await this.StartApiAsync(services => services
            .AddSupabase(FakeSupabaseProject.Url, "sb_secret_test")
            .AddSupabaseUserClient());
        var token = this.project.IssueToken();
        await api.GetAsync("/as-user/table", token);
        this.LastRequest().Should().BeEquivalentTo(new { Authorization = $"Bearer {token}", ApiKey = FakeSupabaseProject.PublishableKey });
    }

    [TestMethod]
    public async Task AddSupabaseUserClient_ShouldThrow_GivenNoSupabaseSchemeWithThatName()
    {
        await using var api = await this.StartApiAsync(services => services.AddSupabaseUserClient(OtherScheme));
        var call = () => api.GetAsync("/as-user/table", null);
        await call.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("AddSupabaseUserClient found no Supabase authentication scheme named 'Other'. Register it with AddSupabaseJwtBearer.");
    }

    private FakeSupabaseProject.DataRequest LastRequest() => this.project.DataRequests.Last();

    private static void UseTheProject(SupabaseJwtBearerOptions options)
    {
        options.Url = FakeSupabaseProject.Url;
        options.PublishableKey = FakeSupabaseProject.PublishableKey;
    }

    private Task<TestApi> StartApiAsync(Action<IServiceCollection> addServices) =>
        TestApi.StartAsync(this.project, authentication => authentication.AddSupabaseJwtBearer(UseTheProject), addServices: addServices);
}
