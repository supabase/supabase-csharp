using System;
using System.Security.Claims;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.AspNetCore.Authentication;

namespace AspNetCore.Authentication.Tests.Options;

/// <summary>
/// Every public entry point names the argument a caller passed as null.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class ArgumentTests
{
    private static readonly AuthenticationBuilder Builder = new ServiceCollection().AddAuthentication();
    private static readonly IConfiguration Configuration = new ConfigurationBuilder().Build();
    private static readonly Action<SupabaseJwtBearerOptions> ConfigureOptions = _ => { };
    private static readonly Action<JwtBearerOptions> ConfigureJwtBearer = _ => { };

    [TestMethod]
    public void AddSupabaseJwtBearer_ShouldNameTheNullArgument()
    {
        using (new AssertionScope())
        {
            ShouldName("builder", () => SupabaseAuthenticationBuilderExtensions.AddSupabaseJwtBearer(null!, Configuration, ConfigureJwtBearer));
            ShouldName("configuration", () => Builder.AddSupabaseJwtBearer((IConfiguration) null!, ConfigureJwtBearer));
            ShouldName("configureJwtBearer", () => Builder.AddSupabaseJwtBearer(Configuration, null!));
            ShouldName("builder", () => SupabaseAuthenticationBuilderExtensions.AddSupabaseJwtBearer(null!, ConfigureOptions, ConfigureJwtBearer));
            ShouldName("configureOptions", () => Builder.AddSupabaseJwtBearer((Action<SupabaseJwtBearerOptions>) null!, ConfigureJwtBearer));
            ShouldName("configureJwtBearer", () => Builder.AddSupabaseJwtBearer(ConfigureOptions, null!));
        }
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    public void AddSupabaseJwtBearer_ShouldNameTheMissingScheme(string? scheme)
    {
        using (new AssertionScope())
        {
            ShouldRejectScheme(() => Builder.AddSupabaseJwtBearer(scheme!, Configuration, ConfigureJwtBearer));
            ShouldRejectScheme(() => Builder.AddSupabaseJwtBearer(scheme!, ConfigureOptions, ConfigureJwtBearer));
        }
    }

    [TestMethod]
    public void AddSupabaseUserClient_ShouldNameTheNullServices() =>
        ShouldName("services", () => SupabaseUserClientServiceCollectionExtensions.AddSupabaseUserClient(null!));

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    public void AddSupabaseUserClient_ShouldNameTheMissingScheme(string? scheme) =>
        ShouldRejectScheme(() => new ServiceCollection().AddSupabaseUserClient(scheme!));

    [TestMethod]
    public void ClaimsPrincipalExtensions_ShouldNameTheNullUser()
    {
        using (new AssertionScope())
        {
            ShouldName("user", () => ((ClaimsPrincipal) null!).GetSupabaseUserId());
            ShouldName("user", () => ((ClaimsPrincipal) null!).IsAnonymousSupabaseUser());
            ShouldName("user", () => ((ClaimsPrincipal) null!).GetAppMetadata());
            ShouldName("user", () => ((ClaimsPrincipal) null!).GetUserMetadata<object>());
        }
    }

    [TestMethod]
    public void AuthorizationPolicyBuilderExtensions_ShouldNameTheNullBuilder()
    {
        using (new AssertionScope())
        {
            ShouldName("builder", () => ((AuthorizationPolicyBuilder) null!).RequireNonAnonymousUser());
            ShouldName("builder", () => ((AuthorizationPolicyBuilder) null!).RequireMfa());
        }
    }

    private static void ShouldRejectScheme(Action call) =>
        call.Should().Throw<ArgumentException>().WithParameterName("authenticationScheme");

    private static void ShouldName(string parameter, Action call) =>
        call.Should().Throw<ArgumentNullException>().WithParameterName(parameter);
}
