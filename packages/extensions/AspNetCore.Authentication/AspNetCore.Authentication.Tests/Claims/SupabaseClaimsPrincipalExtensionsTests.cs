using System;
using System.Security.Claims;
using System.Text.Json;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.AspNetCore.Authentication;

namespace AspNetCore.Authentication.Tests.Claims;

/// <summary>
/// What the <see cref="SupabaseClaimsPrincipalExtensions"/> read from the claims of a Supabase access token.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class SupabaseClaimsPrincipalExtensionsTests
{
    [TestMethod]
    public void GetSupabaseUserId_ShouldReturnTheSubject()
    {
        var userId = Guid.NewGuid();
        User(new Claim("sub", userId.ToString())).GetSupabaseUserId().Should().Be(userId);
    }

    [TestMethod]
    public void GetSupabaseUserId_ShouldThrow_GivenNoSubject() =>
        FluentActions.Invoking(() => User().GetSupabaseUserId()).Should().Throw<InvalidOperationException>()
            .WithMessage("*Protect the endpoint with RequireAuthorization() or [Authorize].");

    [TestMethod]
    public void GetSupabaseUserId_ShouldThrow_GivenASubjectThatIsNotAUuid() =>
        FluentActions.Invoking(() => User(new Claim("sub", "service-account")).GetSupabaseUserId()).Should().Throw<InvalidOperationException>();

    [TestMethod]
    [DataRow("true", true)]
    [DataRow("True", true)]
    [DataRow("false", false)]
    [DataRow("yes", false)]
    public void IsAnonymousSupabaseUser_ShouldReadTheClaim(string claim, bool expected) =>
        User(new Claim("is_anonymous", claim)).IsAnonymousSupabaseUser().Should().Be(expected);

    [TestMethod]
    public void IsAnonymousSupabaseUser_ShouldReturnFalse_GivenNoClaim() =>
        User().IsAnonymousSupabaseUser().Should().BeFalse();

    [TestMethod]
    public void GetAppMetadata_ShouldReturnTheMetadataObject() =>
        User(new Claim("app_metadata", """{"plan":"pro"}""")).GetAppMetadata().GetProperty("plan").GetString().Should().Be("pro");

    [TestMethod]
    public void GetAppMetadata_ShouldReturnAnEmptyObject_GivenNoClaim() =>
        User().GetAppMetadata().EnumerateObject().Should().BeEmpty();

    [TestMethod]
    public void GetAppMetadata_ShouldThrow_GivenAClaimThatIsNotJson() =>
        FluentActions.Invoking(() => User(new Claim("app_metadata", "pro")).GetAppMetadata()).Should().Throw<JsonException>();

    [TestMethod]
    public void GetAppMetadataOfT_ShouldMatchSnakeCaseKeys() =>
        User(new Claim("app_metadata", """{"plan":"pro","seat_count":3}""")).GetAppMetadata<AppMetadata>().Should().Be(new AppMetadata("pro", 3),
            "Supabase's own metadata keys are snake_case");

    [TestMethod]
    public void GetAppMetadataOfT_ShouldIgnoreTheKeysCase() =>
        User(new Claim("app_metadata", """{"Plan":"pro","SEAT_COUNT":3}""")).GetAppMetadata<AppMetadata>().Should().Be(new AppMetadata("pro", 3));

    [TestMethod]
    public void GetAppMetadataOfT_ShouldReadAnEmptyObject_GivenNoClaim() =>
        User().GetAppMetadata<AppMetadata>().Should().Be(new AppMetadata(null, 0));

    [TestMethod]
    public void GetUserMetadata_ShouldReturnTheMetadataObject() =>
        User(new Claim("user_metadata", """{"full_name":"Ada"}""")).GetUserMetadata().GetProperty("full_name").GetString().Should().Be("Ada");

    [TestMethod]
    public void GetUserMetadataOfT_ShouldMatchSnakeCaseKeys() =>
        User(new Claim("user_metadata", """{"full_name":"Ada"}""")).GetUserMetadata<UserMetadata>().Should().Be(new UserMetadata("Ada"));

    [TestMethod]
    public void GetUserMetadataOfT_ShouldNotReadTheAppMetadata() =>
        User(new Claim("app_metadata", """{"full_name":"Ada"}""")).GetUserMetadata<UserMetadata>().Should().Be(new UserMetadata(null));

    private static ClaimsPrincipal User(params Claim[] claims) => new(new ClaimsIdentity(claims, "Bearer"));

    private sealed record AppMetadata(string? Plan, int SeatCount);

    private sealed record UserMetadata(string? FullName);
}
