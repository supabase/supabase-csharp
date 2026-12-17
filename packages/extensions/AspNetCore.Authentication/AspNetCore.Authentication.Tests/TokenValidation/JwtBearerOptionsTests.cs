using System;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.AspNetCore.Authentication;

namespace AspNetCore.Authentication.Tests.TokenValidation;

/// <summary>
/// The <see cref="JwtBearerOptions"/> <c>AddSupabaseJwtBearer</c> sets up, where they matter beyond which tokens pass.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class JwtBearerOptionsTests
{
    [TestMethod]
    public void AddSupabaseJwtBearer_ShouldRequireHttps_GivenAHostedProject() =>
        Resolve("https://xyz.supabase.co").RequireHttpsMetadata.Should().BeTrue("signing keys must not be read over plain HTTP from the network");

    [TestMethod]
    [DataRow("http://127.0.0.1:54321")]
    [DataRow("http://localhost:54321")]
    public void AddSupabaseJwtBearer_ShouldAllowHttp_GivenALocalStack(string url) =>
        Resolve(url).RequireHttpsMetadata.Should().BeFalse("supabase start serves the local stack over HTTP");

    [TestMethod]
    public void AddSupabaseJwtBearer_ShouldRefreshTheSigningKeysEveryTenMinutes() =>
        Resolve("https://xyz.supabase.co").AutomaticRefreshInterval.Should().Be(TimeSpan.FromMinutes(10),
            "Supabase Auth serves its JWKS with max-age=600, and publishes a standby key before it signs with it");

    private static JwtBearerOptions Resolve(string url)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddAuthentication().AddSupabaseJwtBearer(options =>
        {
            options.Url = url;
            options.PublishableKey = "sb_publishable_test";
        });
        return services.BuildServiceProvider().GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
    }
}
