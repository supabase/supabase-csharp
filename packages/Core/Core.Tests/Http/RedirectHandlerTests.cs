using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Core.Http;

namespace Core.Tests.Http;

/// <summary>Covers <see cref="RedirectHandler"/>: which redirects it follows and what the next request keeps.</summary>
[TestClass]
[TestCategory("Unit")]
public class RedirectHandlerTests
{
    private const string Project = "https://project.supabase.co/rest/v1/todos";

    [TestMethod]
    [DataRow(Project, "https://other.example/x")]
    [DataRow(Project, "https://project.supabase.co:8443/x")]
    [DataRow("http://localhost:54321/x", "http://localhost/x")]
    public void TryRedirect_ShouldDropTheApiKey_GivenAnotherHost(string source, string location)
    {
        using var request = RequestTo(source);
        Redirect(request, location).Should().BeTrue();
        request.RequestUri.Should().Be(new Uri(location));
        request.Headers.Contains("apikey").Should().BeFalse("the key belongs to the project's host");
    }

    [TestMethod]
    [DataRow(Project, "/moved")]
    [DataRow("http://project.supabase.co/x", "https://project.supabase.co/x")]
    [DataRow("http://localhost:54321/x", "https://localhost:54321/x")]
    public void TryRedirect_ShouldKeepTheApiKey_GivenTheSameHost(string source, string location)
    {
        using var request = RequestTo(source);
        Redirect(request, location).Should().BeTrue();
        request.RequestUri.Should().Be(new Uri(new Uri(source), location));
        request.Headers.Contains("apikey").Should().BeTrue();
        request.Headers.Authorization.Should().BeNull("HttpClientHandler drops it on every redirect");
    }

    [TestMethod]
    [DataRow(200, "/moved")]
    [DataRow(304, "/moved")]
    [DataRow(302, null)]
    [DataRow(302, "http://project.supabase.co/x")]
    public void TryRedirect_ShouldLeaveTheRequestAlone_GivenNothingToFollow(int status, string? location)
    {
        using var request = RequestTo(Project);
        Redirect(request, location, status).Should().BeFalse();
        request.RequestUri.Should().Be(new Uri(Project));
        request.Headers.Authorization.Should().NotBeNull();
    }

    [TestMethod]
    [DataRow("POST", 300, "GET")]
    [DataRow("POST", 301, "GET")]
    [DataRow("POST", 302, "GET")]
    [DataRow("POST", 303, "GET")]
    [DataRow("PUT", 303, "GET")]
    [DataRow("HEAD", 303, "HEAD")]
    [DataRow("PUT", 302, "PUT")]
    [DataRow("POST", 307, "POST")]
    [DataRow("POST", 308, "POST")]
    public void TryRedirect_ShouldPickTheMethodHttpClientHandlerPicks(string method, int status, string expected)
    {
        using var request = RequestTo(Project);
        request.Method = new HttpMethod(method);
        request.Content = new StringContent("body");
        Redirect(request, "/moved", status).Should().BeTrue();
        request.Method.Method.Should().Be(expected);
        (request.Content is null).Should().Be(expected != method, "a request switched to GET has no body");
    }

    private static HttpRequestMessage RequestTo(string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("apikey", "key");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "token");
        return request;
    }

    private static bool Redirect(HttpRequestMessage request, string? location, int status = 302)
    {
        using var response = new HttpResponseMessage((HttpStatusCode)status);
        if (location != null)
            response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
        return RedirectHandler.TryRedirect(request, response);
    }
}
