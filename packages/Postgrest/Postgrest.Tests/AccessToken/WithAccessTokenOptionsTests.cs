using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Core.Http;
using Supabase.Postgrest;
using Supabase.Postgrest.RetryTransientFailures;

namespace Postgrest.Tests.AccessToken;

/// <summary>
///     What a client derived with <see cref="Client.WithAccessToken(string)" /> starts from: the URL and every option of
///     the client it came from, with only the token source replaced, and a null token or callback refused before any
///     request.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class WithAccessTokenOptionsTests
{
    private const string BaseUrl = "http://localhost:3000";

    [TestMethod]
    public void WithAccessToken_ShouldKeepEveryOtherOption()
    {
        var original = new Client(BaseUrl, ConfiguredOptions());
        original.WithAccessToken("user-token").Options.Should().BeEquivalentTo(original.Options, options => options.Excluding(x => x.RetrieveAccessToken),
            "a derived client differs from the one it came from by its token only");
    }

    [TestMethod]
    public void WithAccessToken_ShouldDropTheCallback_GivenAFixedToken() =>
        new Client(BaseUrl).WithAccessToken(_ => Task.FromResult<string?>("parent-token")).WithAccessToken("user-token").Options.RetrieveAccessToken
            .Should().BeNull("a client with a fixed token never asks a callback for one");

    [TestMethod]
    public void WithAccessToken_ShouldKeepTheBaseUrl() =>
        new Client(BaseUrl).WithAccessToken("user-token").BaseUrl.Should().Be(BaseUrl);

    [TestMethod]
    public void WithAccessToken_ShouldThrow_GivenNullToken()
    {
        var act = () => new Client(BaseUrl).WithAccessToken((string) null!);
        act.Should().Throw<ArgumentNullException>().WithParameterName("accessToken");
    }

    [TestMethod]
    public void WithAccessToken_ShouldThrow_GivenNullCallback()
    {
        var act = () => new Client(BaseUrl).WithAccessToken((Func<CancellationToken, Task<string?>>) null!);
        act.Should().Throw<ArgumentNullException>().WithParameterName("retrieveAccessToken");
    }

    private static ClientOptions ConfiguredOptions() => new()
    {
        Schema = "personal",
        SerializeEnumsAsStrings = true,
        Headers = new Dictionary<string, string> { { "apikey", "project-key" } },
        QueryParams = new Dictionary<string, string> { { "tenant", "acme" } },
        RetrieveAccessToken = _ => Task.FromResult<string?>("parent-token"),
        AutoRetry = AutoRetry.Disabled,
        TracePropagation = TracePropagation.Disabled,
        Logger = NullLogger.Instance,
        TimeProvider = new FakeTimeProvider(),
        Timeout = TimeSpan.FromSeconds(5),
        HttpClient = new HttpClient(),
        Proxy = new WebProxy("http://proxy.local:8080")
    };
}
