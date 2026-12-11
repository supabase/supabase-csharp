using System;
using System.Threading.Tasks;
using AspNetCore.Authentication.Tests.Support;
using FluentAssertions;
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
        new SupabaseJwtBearerOptions().Should().BeEquivalentTo(new { Url = string.Empty, Audiences = Array.Empty<string>(), LegacyJwtSecret = (string?) null },
            "no URL is assumed, no audience means authenticated, and the legacy secret is opt-in");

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
        FluentActions.Invoking(() => Resolve(options => options.Audiences = new[] { "authenticated", audience })).Should().Throw<OptionsValidationException>()
            .WithMessage("SupabaseJwtBearerOptions.Audiences must not hold an empty audience.");

    [TestMethod]
    public void AddSupabaseJwtBearer_ShouldRejectTheAudiences_GivenNone() =>
        FluentActions.Invoking(() => Resolve(options => options.Audiences = null!)).Should().Throw<OptionsValidationException>();

    [TestMethod]
    public void AddSupabaseJwtBearer_ShouldRejectTheLegacyJwtSecret_GivenItIsShorterThan32Characters() =>
        FluentActions.Invoking(() => Resolve(options => options.LegacyJwtSecret = new string('s', 31))).Should().Throw<OptionsValidationException>()
            .WithMessage("SupabaseJwtBearerOptions.LegacyJwtSecret must be the project's JWT secret, at least 32 characters long*");

    [TestMethod]
    public void AddSupabaseJwtBearer_ShouldAcceptTheLegacyJwtSecret_GivenItHas32Characters() =>
        Resolve(options => options.LegacyJwtSecret = new string('s', 32)).LegacyJwtSecret.Should().HaveLength(32);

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
            configure(options);
        });
        return services.BuildServiceProvider().GetRequiredService<IOptions<SupabaseJwtBearerOptions>>().Value;
    }
}
