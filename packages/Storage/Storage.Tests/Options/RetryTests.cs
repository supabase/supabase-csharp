using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Core.Http;
using Supabase.Storage;
using Supabase.Storage.Exceptions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Storage.Tests.Options;

/// <summary>
/// The obsolete <see cref="ClientOptions.Retry"/> reaching the transport: a policy that allows a retry keeps its behavior,
/// writes included, and uploads are sent once. <see cref="ClientOptions.MaxAttempts"/> can still turn it off.
/// </summary>
[TestClass]
[TestCategory("Contract")]
[Obsolete("Pins the obsolete ClientOptions.Retry until it is removed in v9.")]
public class RetryTests
{
    private static readonly RetryOptions RetryOnce = new() { MaxRetries = 1, BaseDelay = TimeSpan.FromMilliseconds(1) };

    private WireMockServer server = null!;

    [TestInitialize]
    public void SetUp() => this.server = WireMockServer.Start();

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    public async Task ListBuckets_ShouldRetryUntilSuccess_GivenRetryableStatus()
    {
        this.server.Given(Request.Create().WithPath("/bucket").UsingGet())
            .InScenario("retry").WillSetStateTo("retried")
            .RespondWith(Response.Create().WithStatusCode(503));
        this.server.Given(Request.Create().WithPath("/bucket").UsingGet())
            .InScenario("retry").WhenStateIs("retried")
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("[{\"id\":\"a\",\"name\":\"a\"}]"));

        var buckets = await this.RetryingClient().ListBucketsAsync();

        buckets.Should().ContainSingle().Which.Name.Should().Be("a");
    }

    [TestMethod]
    public async Task Upload_ShouldNotRetry_GivenRetryOptions()
    {
        this.server.Given(Request.Create().WithPath("/object/photos/a.bin").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(503));

        var act = () => this.RetryingClient().From("photos").Upload(new byte[] { 1 }, "a.bin");

        await act.Should().ThrowAsync<SupabaseStorageException>();
        this.server.LogEntries.Should().ContainSingle("an upload is sent once, its body is not replayed");
    }

    [TestMethod]
    public async Task DeleteBucket_ShouldRetryUntilSuccess_GivenRetryableStatus()
    {
        this.server.Given(Request.Create().WithPath("/bucket/photos").UsingDelete())
            .InScenario("retry").WillSetStateTo("retried")
            .RespondWith(Response.Create().WithStatusCode(503));
        this.server.Given(Request.Create().WithPath("/bucket/photos").UsingDelete())
            .InScenario("retry").WhenStateIs("retried")
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("""{"message":"Successfully deleted"}"""));

        var deleted = await this.RetryingClient().DeleteBucketAsync("photos");

        deleted!.Message.Should().Be("Successfully deleted", "the obsolete policy retries every method until it is removed");
    }

    [TestMethod]
    public void Retry_ShouldAllowNoRetry_GivenDefaultOptions() =>
        new ClientOptions().Retry.MaxRetries.Should().Be(0, "an unconfigured policy leaves retries to MaxAttempts");

    [TestMethod]
    public async Task ListBuckets_ShouldBeSentOnce_GivenASingleAttempt()
    {
        this.server.Given(Request.Create().WithPath("/bucket").UsingGet()).RespondWith(Response.Create().WithStatusCode(503));
        var client = new Client(this.server.Url!, new ClientOptions { Retry = RetryOnce, MaxAttempts = 1 });

        var act = () => client.ListBucketsAsync();

        await act.Should().ThrowAsync<SupabaseStorageException>();
        this.server.LogEntries.Should().ContainSingle("one attempt turns the obsolete policy off too");
    }

    private Client RetryingClient() => new(this.server.Url!, new ClientOptions { Retry = RetryOnce });
}
