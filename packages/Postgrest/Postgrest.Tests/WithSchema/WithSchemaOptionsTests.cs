using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Core.Http;
using Supabase.Postgrest;
using Supabase.Postgrest.RetryTransientFailures;

namespace Postgrest.Tests.WithSchema;

/// <summary>
///     What a client derived with <see cref="Client.WithSchema" /> starts from: the URL and every option of the client
///     it came from, with only the schema replaced, and a null schema refused before any request.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class WithSchemaOptionsTests
{
    private const string BaseUrl = "http://localhost:3000";
    private const string SelectedSchema = "personal";

    [TestMethod]
    public void WithSchema_ShouldKeepEveryOtherOption()
    {
        var original = new Client(BaseUrl, ConfiguredOptions());
        original.WithSchema(SelectedSchema).Options.Should().BeEquivalentTo(original.Options, options => options.Excluding(x => x.Schema),
            "a derived client differs from the one it came from by its schema only");
    }

    [TestMethod]
    public void WithSchema_ShouldSelectTheSchema() =>
        new Client(BaseUrl).WithSchema(SelectedSchema).Options.Schema.Should().Be(SelectedSchema);

    [TestMethod]
    public void WithSchema_ShouldKeepTheBaseUrl() =>
        new Client(BaseUrl).WithSchema(SelectedSchema).BaseUrl.Should().Be(BaseUrl);

    [TestMethod]
    public void WithSchema_ShouldKeepTheHeaderNameComparer()
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "apikey", "project-key" } };
        new Client(BaseUrl, new ClientOptions { Headers = headers }).WithSchema(SelectedSchema).Options.Headers.Should().ContainKey("APIKEY", "header names stay case-insensitive when the caller made them so");
    }

    [TestMethod]
    public void WithSchema_ShouldKeepTheQueryParameterNameComparer()
    {
        var queryParams = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "apikey", "project-key" } };
        new Client(BaseUrl, new ClientOptions { QueryParams = queryParams }).WithSchema(SelectedSchema).Options.QueryParams.Should().ContainKey("APIKEY");
    }

    [TestMethod]
    public void WithSchema_ShouldThrow_GivenNullSchema()
    {
        var act = () => new Client(BaseUrl).WithSchema(null!);
        act.Should().Throw<ArgumentNullException>().WithParameterName("schema");
    }

    private static ClientOptions ConfiguredOptions() => new()
    {
        Schema = "public",
        SerializeEnumsAsStrings = true,
        Headers = new Dictionary<string, string> { { "apikey", "project-key" } },
        QueryParams = new Dictionary<string, string> { { "tenant", "acme" } },
        RetrieveAccessToken = _ => Task.FromResult<string?>("user-token"),
        AutoRetry = AutoRetry.Disabled,
        TracePropagation = TracePropagation.Disabled,
        Logger = NullLogger.Instance,
        TimeProvider = new FakeTimeProvider(),
        Timeout = TimeSpan.FromSeconds(5),
        HttpClient = new HttpClient(),
        Proxy = new WebProxy("http://proxy.local:8080")
    };
}
