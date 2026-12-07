#region

using System.Text.Json;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue.GetAuthorizationDetails;

#endregion

namespace Gotrue.Tests.GetAuthorizationDetails;

/// <summary>Pins how the space-separated <c>scope</c> of an OAuth authorization request is read into a list of scopes.</summary>
[TestClass]
[TestCategory("Unit")]
public class OAuthAuthorizationDetailsScopesTests
{
    [TestMethod]
    [DataRow("""{"scope":"openid profile email"}""")]
    [DataRow("""{"scope":"  openid   profile email "}""")]
    public void Deserialize_ShouldSplitScopesOnSpaces_GivenSpaceSeparatedScope(string body) =>
        JsonSerializer.Deserialize<OAuthAuthorizationDetails>(body)!.Scopes.Should().Equal(["openid", "profile", "email"],
            "RFC 6749 section 3.3 separates scopes with spaces, and an empty entry is no scope");

    [TestMethod]
    [DataRow("""{"scope":""}""")]
    [DataRow("""{"scope":null}""")]
    [DataRow("{}")]
    public void Deserialize_ShouldReadNoScopes_GivenNoScope(string body) =>
        JsonSerializer.Deserialize<OAuthAuthorizationDetails>(body)!.Scopes.Should().BeEmpty("the scopes are never null");

    [TestMethod]
    public void Serialize_ShouldJoinScopesWithSpaces_GivenScopes() =>
        JsonSerializer.Serialize(new OAuthAuthorizationDetails { Scopes = ["openid", "email"] }).Should().Contain("\"scope\":\"openid email\"",
            "the scopes are written back in the wire's space-separated form");
}
