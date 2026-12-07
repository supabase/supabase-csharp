#region

using System;
using System.Text.Json;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue.Common;
using Supabase.Gotrue.GetAuthorizationDetails;

#endregion

namespace Gotrue.Tests.GetAuthorizationDetails;

/// <summary>Pins how an OAuth authorization response is told apart as details or a redirect when read from JSON.</summary>
[TestClass]
[TestCategory("Unit")]
public class OAuthAuthorizationResponseConverterTests
{
    [TestMethod]
    public void Deserialize_ShouldReadDetails_GivenBodyWithoutRedirectUrl() =>
        JsonSerializer.Deserialize<OAuthAuthorizationResponse>(OAuthAuthorizationResponses.Details)!.Should().BeEquivalentTo(
            new { Details = new { AuthorizationId = "authorization-id" }, Redirect = (OAuthRedirect?) null });

    [TestMethod]
    public void Deserialize_ShouldReadRedirect_GivenBodyWithRedirectUrl() =>
        JsonSerializer.Deserialize<OAuthAuthorizationResponse>(OAuthAuthorizationResponses.Redirect)!.Should().BeEquivalentTo(
            new { Details = (OAuthAuthorizationDetails?) null, Redirect = new { RedirectUrl = new Uri("https://app.example/callback?code=auth-code&state=state") } });

    [TestMethod]
    public void Deserialize_ShouldThrowJsonException_GivenBodyThatIsNotAnObject()
    {
        var reading = () => JsonSerializer.Deserialize<OAuthAuthorizationResponse>("[]");
        reading.Should().Throw<JsonException>().WithMessage("The OAuth authorization response must be a JSON object.", "an authorization is an object, either details or a redirect");
    }

    [TestMethod]
    public void Serialize_ShouldThrowNotSupportedException_GivenResponse()
    {
        var writing = () => JsonSerializer.Serialize(new OAuthAuthorizationResponse());
        writing.Should().Throw<NotSupportedException>().WithMessage("An OAuth authorization response is only read from the auth server.*", "a response is only read from the auth server");
    }
}
