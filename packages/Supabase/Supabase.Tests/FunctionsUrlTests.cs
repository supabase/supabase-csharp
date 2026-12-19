using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Supabase.Tests;

/// <summary>
/// The URL an Edge Function is called on, for hosted and self-hosted projects.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class FunctionsUrlTests
{
    private readonly RecordingHandler handler = new();

    private SupabaseOptions Options => new() { HttpClient = new HttpClient(this.handler) };

    [TestMethod]
    [DataRow("https://abcdefgh.supabase.co", "https://abcdefgh.functions.supabase.co/hello")]
    [DataRow("https://abcdefgh.supabase.in", "https://abcdefgh.functions.supabase.in/hello")]
    public async Task Client_ShouldCallTheFunctionsHost_GivenAHostedProject(string projectUrl, string expected)
    {
        await new Supabase.Client(projectUrl, "test-key", this.Options).Functions.Invoke("hello");
        this.handler.RequestUri.Should().Be(new Uri(expected));
    }

    [TestMethod]
    [DataRow("https://abc.supabase.company.io")]
    [DataRow("https://supabase.internal:8000")]
    public async Task Client_ShouldCallTheProjectUrl_GivenASelfHostedProject(string projectUrl)
    {
        await new Supabase.Client(projectUrl, "test-key", this.Options).Functions.Invoke("hello");
        this.handler.RequestUri.Should().Be(new Uri($"{projectUrl}/functions/v1/hello"));
    }

    [TestMethod]
    [DataRow("https://abcdefgh.supabase.co")]
    [DataRow("https://supabase.company.io")]
    public async Task StatelessClient_ShouldCallTheProjectUrl(string projectUrl)
    {
        await StatelessClient.Functions(projectUrl, "test-key", this.Options).Invoke("hello");
        this.handler.RequestUri.Should().Be(new Uri($"{projectUrl}/functions/v1/hello"));
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        internal Uri? RequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.RequestUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage { Content = new StringContent("{}") });
        }
    }
}
