using System.Security.Claims;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.AspNetCore.Authentication;

namespace AspNetCore.Authentication.Tests.Policies;

/// <summary>
/// Who the <see cref="SupabasePolicies"/> that <c>AddSupabaseJwtBearer</c> registers let through.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class SupabasePoliciesTests
{
    [TestMethod]
    public async Task NonAnonymousUser_ShouldLetThrough_GivenASignedInUser() =>
        (await Allows(SupabasePolicies.NonAnonymousUser, SignedIn(new Claim("is_anonymous", "false")))).Should().BeTrue();

    [TestMethod]
    public async Task NonAnonymousUser_ShouldRefuse_GivenAnAnonymousUser() =>
        (await Allows(SupabasePolicies.NonAnonymousUser, SignedIn(new Claim("is_anonymous", "true")))).Should().BeFalse(
            "anonymous users hold valid tokens with role authenticated");

    [TestMethod]
    public async Task NonAnonymousUser_ShouldRefuse_GivenNoSignedInUser() =>
        (await Allows(SupabasePolicies.NonAnonymousUser, new ClaimsPrincipal(new ClaimsIdentity()))).Should().BeFalse();

    [TestMethod]
    [DataRow("aal2")]
    [DataRow("aal3")]
    public async Task Mfa_ShouldLetThrough_GivenAMultiFactorAssuranceLevel(string aal) =>
        (await Allows(SupabasePolicies.Mfa, SignedIn(new Claim("aal", aal)))).Should().BeTrue("aal3 is stronger than aal2");

    [TestMethod]
    public async Task Mfa_ShouldRefuse_GivenAal1() =>
        (await Allows(SupabasePolicies.Mfa, SignedIn(new Claim("aal", "aal1")))).Should().BeFalse();

    [TestMethod]
    public async Task Mfa_ShouldRefuse_GivenNoSignedInUser() =>
        (await Allows(SupabasePolicies.Mfa, new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("aal", "aal2") })))).Should().BeFalse();

    private static async Task<bool> Allows(string policy, ClaimsPrincipal user) =>
        (await BuildAuthorization().AuthorizeAsync(user, policy)).Succeeded;

    private static ClaimsPrincipal SignedIn(Claim claim) => new(new ClaimsIdentity(new[] { claim }, "Bearer"));

    private static IAuthorizationService BuildAuthorization()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddAuthentication().AddSupabaseJwtBearer(options =>
        {
            options.Url = "https://xyz.supabase.co";
            options.PublishableKey = "sb_publishable_test";
        });
        services.AddAuthorization();
        return services.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
    }
}
