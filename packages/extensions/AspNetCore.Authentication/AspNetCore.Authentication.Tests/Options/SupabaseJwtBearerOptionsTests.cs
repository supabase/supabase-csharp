using System;
using System.Threading.Tasks;
using AspNetCore.Authentication.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.AspNetCore.Authentication;

namespace AspNetCore.Authentication.Tests.Options;

/// <summary>
/// The <see cref="SupabaseJwtBearerOptions"/> checks that fail an API at startup instead of on its first request.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class SupabaseJwtBearerOptionsTests
{
    private const string ValidUrl = "https://xyz.supabase.co";

    [TestMethod]
    public void SupabaseJwtBearerOptions_ShouldStartUnset() =>
        new SupabaseJwtBearerOptions().Should().BeEquivalentTo(new { Url = string.Empty, Audiences = Array.Empty<string>(), PublishableKey = string.Empty },
            "no project is assumed, and no audience means authenticated");

    [TestMethod]
    [DataRow("")]
    [DataRow("xyz.supabase.co")]
    [DataRow("/auth/v1")]
    [DataRow("ftp://xyz.supabase.co")]
    public void AddSupabaseJwtBearer_ShouldRejectTheUrl_GivenItIsNotAnAbsoluteHttpUrl(string url) =>
        FluentActions.Invoking(() => Resolve(options => options.Url = url)).Should().Throw<OptionsValidationException>()
            .WithMessage("SupabaseJwtBearerOptions.Url must be the project's absolute http or https URL*");

    [TestMethod]
    [DataRow("http://127.0.0.1:54321")]
    [DataRow(ValidUrl)]
    public void AddSupabaseJwtBearer_ShouldAcceptTheUrl_GivenAnAbsoluteHttpUrl(string url) =>
        Resolve(options => options.Url = url).Url.Should().Be(url);

    [TestMethod]
    [DataRow("")]
    [DataRow(" ")]
    public void AddSupabaseJwtBearer_ShouldRejectTheAudiences_GivenAnEmptyAudience(string audience) =>
        FluentActions.Invoking(() => Resolve(options => options.Audiences.Add(audience))).Should().Throw<OptionsValidationException>()
            .WithMessage("SupabaseJwtBearerOptions.Audiences must not hold an empty audience.");

    [TestMethod]
    [DataRow("")]
    [DataRow(" ")]
    public void AddSupabaseJwtBearer_ShouldRequireThePublishableKey(string publishableKey) =>
        FluentActions.Invoking(() => Resolve(options => options.PublishableKey = publishableKey)).Should().Throw<OptionsValidationException>()
            .WithMessage("SupabaseJwtBearerOptions.PublishableKey must be the project's publishable key, or its legacy anon key.");

    [TestMethod]
    public void AddSupabaseJwtBearer_ShouldAcceptThePublishableKey() =>
        Resolve(_ => { }).PublishableKey.Should().Be("sb_publishable_test");

    [TestMethod]
    public async Task AddSupabaseJwtBearer_ShouldFailTheApiAtStartup_GivenInvalidOptions() =>
        await FluentActions.Awaiting(() => TestApi.StartAsync(null, authentication => authentication.AddSupabaseJwtBearer(options => options.Url = string.Empty)))
            .Should().ThrowAsync<OptionsValidationException>("a missing URL must surface at startup, not on the first request");

    private static SupabaseJwtBearerOptions Resolve(Action<SupabaseJwtBearerOptions> configure)
    {
        var services = new ServiceCollection();
        services.AddAuthentication().AddSupabaseJwtBearer(options =>
        {
            options.Url = ValidUrl;
            options.PublishableKey = "sb_publishable_test";
            configure(options);
        });
        return services.BuildServiceProvider().GetRequiredService<IOptionsMonitor<SupabaseJwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
    }
}
