using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Storage.Tests.Support;
using Supabase.Storage;
using Supabase.Storage.AnalyticsBuckets.Iceberg.Common;
using Supabase.Storage.Exceptions;
using Supabase.Storage.FileBuckets.Common;
using Supabase.TestSupport;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using WireMock.Types;

namespace Storage.Tests.RetryTransientFailures;

/// <summary>
///     Which requests the retry rule sends again (storage.configuration.auto_retry): a <c>GET</c>, a <c>HEAD</c> or one
///     of the two listing <c>POST</c>s after a network failure or a transient status, as many times as
///     <see cref="ClientOptions.MaxAttempts" /> allows, each retry counted in <c>X-Retry-Count</c>. Every other request
///     is sent once.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class TransientFailureRetryTests
{
    private const string RetryCountHeader = "X-Retry-Count";
    private const string Buckets = """[{"id":"photos","name":"photos"}]""";

    private readonly FakeTimeProvider clock = new();
    private readonly LogCapture logs = new();
    private WireMockServer server = null!;
    private ScheduledRetries retries = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.retries = new ScheduledRetries(this.clock, this.logs);
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    [DataRow(408)]
    [DataRow(500)]
    [DataRow(502)]
    [DataRow(503)]
    [DataRow(504)]
    [DataRow(520)]
    [DataRow(521)]
    [DataRow(522)]
    [DataRow(523)]
    [DataRow(524)]
    [DataRow(530)]
    public async Task ListBuckets_ShouldRetryUntilSuccess_GivenTransientStatus(int status)
    {
        this.RespondOnceThen(Request.Create().WithPath("/bucket").UsingGet(), Response.Create().WithStatusCode(status), Buckets);
        var list = this.Client().ListBucketsAsync();
        await this.retries.RunUntilCompleted(list);
        (await list).Should().ContainSingle("the spec retries this status as transient").Which.Name.Should().Be("photos");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldRetryUntilSuccess_GivenTooManyRequestsWithARetryAfter()
    {
        this.RespondOnceThen(Request.Create().WithPath("/bucket").UsingGet(), Response.Create().WithStatusCode(429).WithHeader("Retry-After", "2"), Buckets);
        var list = this.Client().ListBucketsAsync();
        await this.retries.RunUntilCompleted(list);
        (await list).Should().ContainSingle("a 429 that says when to come back is retried");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldSendOnce_GivenTooManyRequestsWithoutARetryAfter()
    {
        this.server.Given(Request.Create().UsingGet()).RespondWith(Response.Create().WithStatusCode(429));
        var act = () => this.retries.RunUntilCompleted(this.Client().ListBucketsAsync());
        await act.Should().ThrowAsync<SupabaseStorageException>();
        this.server.LogEntries.Should().ContainSingle("without a Retry-After there is no safe time to come back");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldSendOnce_GivenNonTransientStatus()
    {
        this.server.Given(Request.Create().UsingGet()).RespondWith(Response.Create().WithStatusCode(404));
        var act = () => this.retries.RunUntilCompleted(this.Client().ListBucketsAsync());
        await act.Should().ThrowAsync<SupabaseStorageException>();
        this.server.LogEntries.Should().ContainSingle("any other status is the service's answer, returned as it is");
    }

    [TestMethod]
    public async Task List_ShouldRetryUntilSuccess_GivenServiceUnavailable()
    {
        this.RespondOnceThen(Request.Create().WithPath("/object/list/photos").UsingPost(), Response.Create().WithStatusCode(503), "[]");
        var list = this.Client().From("photos").ListAsync();
        await this.retries.RunUntilCompleted(list);
        (await list).Should().BeEmpty("listing uses POST but changes nothing");
    }

    [TestMethod]
    public async Task ListV2_ShouldRetryUntilSuccess_GivenServiceUnavailable()
    {
        this.RespondOnceThen(Request.Create().WithPath("/object/list-v2/photos").UsingPost(), Response.Create().WithStatusCode(503), """{"hasNext":true}""");
        var list = this.Client().From("photos").ListV2Async();
        await this.retries.RunUntilCompleted(list);
        (await list)!.HasNext.Should().BeTrue("listing uses POST but changes nothing");
    }

    [TestMethod]
    public async Task NamespaceExists_ShouldRetryUntilSuccess_GivenServiceUnavailable()
    {
        this.RespondOnceThen(Request.Create().UsingHead(), Response.Create().WithStatusCode(503), "");
        var exists = this.Client().Analytics.From("analytics-data").NamespaceExistsAsync(IcebergNamespace.Of("sales"));
        await this.retries.RunUntilCompleted(exists);
        (await exists).Should().BeTrue("a HEAD changes nothing, so it is retried like a GET");
    }

    [TestMethod]
    public async Task Download_ShouldRetryUntilSuccess_GivenServiceUnavailable()
    {
        this.RespondOnceThen(Request.Create().WithPath("/object/photos/a.png").UsingGet(), Response.Create().WithStatusCode(503), "image");
        var download = this.Client().From("photos").DownloadAsync("a.png", new DownloadRequestOptions());
        await this.retries.RunUntilCompleted(download);
        Encoding.UTF8.GetString(await download).Should().Be("image", "a download is a GET like any other read");
    }

    [TestMethod]
    public async Task DownloadStream_ShouldRetryUntilSuccess_GivenServiceUnavailable()
    {
        this.RespondOnceThen(Request.Create().WithPath("/object/photos/a.png").UsingGet(), Response.Create().WithStatusCode(503), "image");
        var download = this.Client().From("photos").DownloadStreamAsync("a.png");
        await this.retries.RunUntilCompleted(download);
        using var file = await download;
        Encoding.UTF8.GetString(await file.ReadAsBytesAsync()).Should().Be("image", "the retries end once the stream is returned");
    }

    [TestMethod]
    public async Task Download_ShouldBeSentOnce_GivenTheBodyBreaksOff()
    {
        using var cut = RawHttpServer.CutShort(100, Encoding.UTF8.GetBytes("cut"));
        var act = () => this.retries.RunUntilCompleted(this.Client(url: cut.Url).From("photos").DownloadAsync("a.png", new DownloadRequestOptions()));
        await act.Should().ThrowAsync<IOException>();
        cut.Requests.Should().ContainSingle("retries stop once the response headers arrive, so a broken body is not replayed");
    }

    [TestMethod]
    public async Task DownloadStream_ShouldBeSentOnce_GivenTheBodyBreaksOff()
    {
        using var cut = RawHttpServer.CutShort(100, Encoding.UTF8.GetBytes("cut"));
        var download = this.Client(url: cut.Url).From("photos").DownloadStreamAsync("a.png");
        await this.retries.RunUntilCompleted(download);
        using var file = await download;
        var act = () => this.retries.RunUntilCompleted(file.ReadAsBytesAsync());
        await act.Should().ThrowAsync<HttpRequestException>();
        cut.Requests.Should().ContainSingle("retries stop once the stream is returned, so a broken body is not replayed");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldThrowTheLastAnswer_GivenServiceStaysUnavailable()
    {
        this.server.Given(Request.Create().UsingGet()).RespondWith(Response.Create().WithStatusCode(503));
        var list = this.Client().ListBucketsAsync();
        var act = () => this.retries.RunUntilCompleted(list);
        (await act.Should().ThrowAsync<SupabaseStorageException>()).Which.StatusCode.Should().Be(503, "the last attempt's answer is the outcome");
        this.server.LogEntries.Select(entry => RetryCountOf(entry.RequestMessage!.Headers))
            .Should().Equal([null, "1", "2"], "a request gets three attempts, and the n-th retry carries X-Retry-Count: n");
    }

    [TestMethod]
    public void MaxAttempts_ShouldBeThree_GivenDefaultOptions() =>
        new ClientOptions().MaxAttempts.Should().Be(3, "the spec's default attempt count");

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(5)]
    public async Task ListBuckets_ShouldBeSentAsManyTimesAsTheAttemptCount_GivenServiceStaysUnavailable(int maxAttempts)
    {
        this.server.Given(Request.Create().UsingGet()).RespondWith(Response.Create().WithStatusCode(503));
        var act = () => this.retries.RunUntilCompleted(this.Client(maxAttempts: maxAttempts).ListBucketsAsync());
        await act.Should().ThrowAsync<SupabaseStorageException>();
        this.server.LogEntries.Should().HaveCount(maxAttempts, "the count includes the first attempt, so 1 turns retries off");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldRetryUntilSuccess_GivenANetworkFailure()
    {
        this.RespondWithBuckets();
        var list = this.Client(new FirstAttemptFails(() => new HttpRequestException("connection reset"))).ListBucketsAsync();
        await this.retries.RunUntilCompleted(list);
        (await list).Should().ContainSingle("a network failure before any response is transient");
    }

    [TestMethod]
    public async Task ListBuckets_ShouldRetryUntilSuccess_GivenATimedOutAttempt()
    {
        this.RespondWithBuckets();
        var list = this.Client(new FirstAttemptFails(() => new TaskCanceledException("HttpClient.Timeout elapsed"))).ListBucketsAsync();
        await this.retries.RunUntilCompleted(list);
        (await list).Should().ContainSingle("the timeout of a single attempt is a network failure, not the caller's cancellation");
    }

    [TestMethod]
    [DataRow("POST")]
    [DataRow("PUT")]
    [DataRow("DELETE")]
    public async Task Write_ShouldBeSentOnce_GivenServiceUnavailable(string method)
    {
        this.server.Given(Request.Create().UsingAnyMethod()).RespondWith(Response.Create().WithStatusCode(503));
        var act = () => this.retries.RunUntilCompleted(Write(this.Client(), method));
        await act.Should().ThrowAsync<SupabaseStorageException>();
        this.server.LogEntries.Should().ContainSingle("a write can take effect twice and the Storage API takes no idempotency key");
    }

    [TestMethod]
    public async Task CreateBucket_ShouldBeSentOnce_GivenANetworkFailure()
    {
        this.server.Given(Request.Create().UsingPost()).RespondWith(Response.Create().WithStatusCode(200).WithBody("""{"name":"photos"}"""));
        var create = this.Client(new FirstAttemptFails(() => new HttpRequestException("connection reset"))).CreateBucketAsync("photos");
        var act = () => this.retries.RunUntilCompleted(create);
        await act.Should().ThrowAsync<HttpRequestException>();
        this.server.LogEntries.Should().ContainSingle("the service may have created the bucket before the connection dropped");
    }

    private Client Client(HttpMessageHandler? handler = null, int maxAttempts = 3, string? url = null) =>
        new(url ?? this.server.Url!, new ClientOptions
        {
            MaxAttempts = maxAttempts,
            TimeProvider = this.clock,
            Logger = this.logs.Logger,
            HttpRequestClient = handler is null ? null : new HttpClient(handler)
        });

    private void RespondOnceThen(IRequestBuilder request, IResponseBuilder failure, string body)
    {
        this.server.Given(request).InScenario("retry").WillSetStateTo("retried").RespondWith(failure);
        this.server.Given(request).InScenario("retry").WhenStateIs("retried")
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody(body));
    }

    private void RespondWithBuckets() =>
        this.server.Given(Request.Create().UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody(Buckets));

    private static Task Write(Client client, string method) =>
        method switch
        {
            "POST" => client.From("photos").MoveAsync("a.png", "b.png"),
            "PUT" => client.UpdateBucketAsync("photos"),
            _ => client.DeleteBucketAsync("photos")
        };

    private static string? RetryCountOf(IDictionary<string, WireMockList<string>>? headers) =>
        headers?.FirstOrDefault(header => string.Equals(header.Key, RetryCountHeader, StringComparison.OrdinalIgnoreCase)).Value?.FirstOrDefault();

    private sealed class FirstAttemptFails(Func<Exception> failure) : DelegatingHandler(new HttpClientHandler())
    {
        private int attempts;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            if (Interlocked.Increment(ref this.attempts) > 1)
                return response;

            response.Dispose();
            throw failure();
        }
    }
}
