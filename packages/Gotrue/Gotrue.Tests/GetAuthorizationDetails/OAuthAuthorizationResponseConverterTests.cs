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
        JsonSerializer.Deserialize<IOAuthAuthorizationResponse>(OAuthAuthorizationResponses.Details).Should().BeOfType<OAuthAuthorizationDetails>()
            .Which.AuthorizationId.Should().Be("authorization-id", "a body without a redirect_url carries the details the user consents to");

    [TestMethod]
    public void Deserialize_ShouldReadRedirect_GivenBodyWithRedirectUrl() =>
        JsonSerializer.Deserialize<IOAuthAuthorizationResponse>(OAuthAuthorizationResponses.Redirect).Should().BeOfType<OAuthRedirect>()
            .Which.RedirectUrl.Should().Be(new Uri("https://app.example/callback?code=auth-code&state=state"), "a body with a redirect_url means consent was already granted");

    [TestMethod]
    public void Deserialize_ShouldThrowJsonException_GivenBodyThatIsNotAnObject()
    {
        var reading = () => JsonSerializer.Deserialize<IOAuthAuthorizationResponse>("[]");
        reading.Should().Throw<JsonException>().WithMessage("The OAuth authorization response must be a JSON object.", "an authorization is an object, either details or a redirect");
    }

    [TestMethod]
    public void Serialize_ShouldThrowNotSupportedException_GivenResponse()
    {
        var writing = () => JsonSerializer.Serialize<IOAuthAuthorizationResponse>(new OAuthRedirect());
        writing.Should().Throw<NotSupportedException>().WithMessage("An OAuth authorization response is only read from the auth server.*", "a response is only read from the auth server");
    }
}
