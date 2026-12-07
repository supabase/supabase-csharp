using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;
using Supabase.Storage.Exceptions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using FileOptions = Supabase.Storage.FileOptions;

namespace Storage.Tests.Files
{
    /// <summary>
    /// Contract tests for the resumable (TUS) upload flow driven through BirdMessenger, pinned
    /// hermetically so the interrupt-then-resume behaviour is deterministic: an upload with no cached
    /// session creates one and patches it, whereas an upload whose session URL is already cached resumes
    /// by patching that URL without creating a new session. This is the deterministic home for the logic
    /// the removed live 200 MB cancellation E2E tried — and, on CI, failed — to verify: cancelling a real
    /// upload mid-flight then resuming races the server-side committed offset, which cannot be made
    /// deterministic against a live server.
    /// </summary>
#pragma warning disable CS0618
    [TestClass]
    [TestCategory("Contract")]
    public class ResumableUploadContractTests
    {
        private const string Bucket = "bucket";
        private const string FileName = "a.bin";
        // UploadOrContinue builds the cache key as "{bucket}/{object}/{contentType}"; a null FileOptions
        // defaults the content type, so this is the key a resume looks up.
        private const string CacheKey = "bucket/a.bin/text/plain;charset=UTF-8";
        private const string ResumablePath = "/storage/v1/upload/resumable";
        private const string CacheSeconds = "1234";

        private static readonly byte[] Payload = { 0x1, 0x2, 0x3 };
        private static readonly string EncodedCacheSeconds = Convert.ToBase64String(Encoding.UTF8.GetBytes(CacheSeconds));

        private WireMockServer server = null!;
        private Client client = null!;

        [TestInitialize]
        public void TestInitialize()
        {
            UploadMemoryCache.Clear();
            this.server = WireMockServer.Start();
            this.client = new Client($"{this.server.Url}/storage/v1", new Dictionary<string, string> { { "Authorization", "Bearer test-key" } });
            this.StubTusEndpoints();
        }

        [TestCleanup]
        public void TestCleanup()
        {
            this.server.Stop();
            UploadMemoryCache.Clear();
        }

        [TestMethod]
        public async Task UploadOrResume_ShouldCreateThenPatch_GivenNoCachedSession()
        {
            await this.client.From(Bucket).UploadOrResume(Payload, FileName, new FileOptions());
            using (new AssertionScope())
            {
                this.Paths("POST").Should().Contain(ResumablePath, "a first upload must create a TUS session");
                this.Paths("PATCH").Should().NotBeEmpty("the created session must then be patched with the bytes");
            }
        }

        [TestMethod]
        public async Task UploadOrResume_ShouldCreateWithoutPatching_GivenAnEmptyPayload()
        {
            UploadMemoryCache.Set(CacheKey, $"{this.server.Url}{ResumablePath}/cached-session");
            await this.client.From(Bucket).UploadOrResume(Array.Empty<byte>(), FileName, new FileOptions());
            using (new AssertionScope())
            {
                this.Paths("POST").Should().Contain(ResumablePath, "an empty upload is complete once created, even when an older session is cached (issue #496)");
                this.Paths("PATCH").Should().BeEmpty();
            }
        }

        [TestMethod]
        public async Task UploadOrResume_ShouldResumeCachedSessionWithoutCreating()
        {
            var cachedSession = $"{ResumablePath}/cached-session";
            UploadMemoryCache.Set(CacheKey, $"{this.server.Url}{cachedSession}");
            await this.client.From(Bucket).UploadOrResume(Payload, FileName, new FileOptions());
            using (new AssertionScope())
            {
                this.Paths("POST").Should().BeEmpty("a cached session must be resumed, never re-created");
                this.Paths("PATCH").Should().Contain(cachedSession, "the resume must patch the cached session URL");
            }
        }

        [TestMethod]
        public async Task UploadOrResume_ShouldCloseTheLocalFile()
        {
            var path = Path.GetTempFileName();
            await File.WriteAllBytesAsync(path, Payload);
            await this.client.From(Bucket).UploadOrResume(path, FileName, new FileOptions());
            FluentActions.Invoking(() => File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None).Dispose())
                .Should().NotThrow("the caller must be able to move or delete the file after the upload");
            File.Delete(path);
        }

        [TestMethod]
        public async Task UploadOrResume_ShouldSendMetadataInTheUploadMetadata_GivenLocalFile()
        {
            var path = Path.GetTempFileName();
            await File.WriteAllBytesAsync(path, Payload);
            await this.client.From(Bucket).UploadOrResume(path, FileName, new FileOptions { Metadata = new Dictionary<string, string> { ["k"] = "v" } });
            File.Delete(path);
            var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes("""{"k":"v"}"""));
            this.SentUploadMetadata().Should().Contain($",metadata {encoded}", "a resumable upload stores only the metadata sent in Upload-Metadata");
        }

        [TestMethod]
        public async Task UploadOrResume_ShouldSendCacheControlInTheUploadMetadata_GivenLocalFile()
        {
            var path = Path.GetTempFileName();
            await File.WriteAllBytesAsync(path, Payload);
            await this.client.From(Bucket).UploadOrResume(path, FileName, new FileOptions { CacheControl = CacheSeconds });
            File.Delete(path);
            this.SentUploadMetadata().Should().Contain($"cacheControl {EncodedCacheSeconds}", "a resumable upload takes its cache control only from Upload-Metadata");
        }

        [TestMethod]
        public async Task UploadOrResume_ShouldSendCacheControlInTheUploadMetadata_GivenBytes()
        {
            await this.client.From(Bucket).UploadOrResume(Payload, FileName, new FileOptions { CacheControl = CacheSeconds });
            this.SentUploadMetadata().Should().Contain($"cacheControl {EncodedCacheSeconds}", "a resumable upload takes its cache control only from Upload-Metadata");
        }

        [TestMethod]
        public async Task UploadOrResume_ShouldNotPutHeadersOnTheSharedHttpClient()
        {
            using var injectedClient = new HttpClient();
            injectedClient.DefaultRequestHeaders.Add("X-Injected", "true");
            var storage = new Client($"{this.server.Url}/storage/v1", new ClientOptions { HttpUploadClient = injectedClient },
                new Dictionary<string, string> { { "Authorization", "Bearer test-key" } });
            await storage.From(Bucket).UploadOrResume(Payload, FileName, new FileOptions());
            using (new AssertionScope())
            {
                injectedClient.DefaultRequestHeaders.Select(header => header.Key).Should().Equal(new[] { "X-Injected" },
                    "an upload must not leave its headers on a client other uploads share (issue #469)");
                this.server.LogEntries.Select(entry => entry.RequestMessage!.Headers!.Keys).Should().OnlyContain(
                    keys => keys.Contains("Authorization") && keys.Contains("X-Injected"),
                    "every TUS request must carry both the upload's headers and the caller's own (issue #469)");
            }
        }

        [TestMethod]
        public async Task UploadOrResume_ShouldThrow_GivenCancelAfterFirstChunk()
        {
            const int chunk = 6 * 1024 * 1024;
            this.server.Given(Request.Create().UsingPatch().WithHeader("Upload-Offset", "0"))
                .RespondWith(Response.Create().WithStatusCode(204)
                    .WithHeader("Tus-Resumable", "1.0.0")
                    .WithHeader("Upload-Offset", chunk.ToString(CultureInfo.InvariantCulture)));
            var cts = new CancellationTokenSource();

            var act = () => this.client.From(Bucket).UploadOrResume(new byte[chunk + 1], FileName, new FileOptions(), (_, _) => cts.Cancel(), cts.Token);

            await act.Should().ThrowAsync<OperationCanceledException>("only the first chunk was sent (issue #474)");
        }

        [TestMethod]
        public async Task UploadOrResume_ShouldThrow_GivenAChunkTimeout()
        {
            this.server.Given(Request.Create().UsingPatch())
                .RespondWith(Response.Create().WithStatusCode(204).WithDelay(TimeSpan.FromSeconds(1)));
            var storage = new Client($"{this.server.Url}/storage/v1", new ClientOptions { HttpUploadTimeout = TimeSpan.FromMilliseconds(200) },
                new Dictionary<string, string> { { "Authorization", "Bearer test-key" } });

            var act = () => storage.From(Bucket).UploadOrResume(Payload, FileName, new FileOptions());

            await act.Should().ThrowAsync<TaskCanceledException>("the chunk timed out (issue #474)");
        }

        [TestMethod]
        public async Task UploadOrResume_ShouldThrow_GivenANon204ChunkResponse()
        {
            this.server.Given(Request.Create().UsingPatch())
                .RespondWith(Response.Create().WithStatusCode(200));

            var act = () => this.client.From(Bucket).UploadOrResume(Payload, FileName, new FileOptions());

            await act.Should().ThrowAsync<SupabaseStorageException>("TUS acknowledges a chunk with 204 only (issue #474)");
        }

        [TestMethod]
        public async Task UploadOrResume_ShouldThrow_GivenACreateResponseWithoutLocation()
        {
            this.server.Given(Request.Create().UsingPost())
                .RespondWith(Response.Create().WithStatusCode(201).WithHeader("Tus-Resumable", "1.0.0"));

            var act = () => this.client.From(Bucket).UploadOrResume(Payload, FileName, new FileOptions());

            (await act.Should().ThrowAsync<SupabaseStorageException>("a create reply without a Location header leaves nothing to patch"))
                .WithMessage("*Location*");
        }

        [TestMethod]
        public async Task UploadOrResume_ShouldThrowTheServerError_GivenARejectedCreate()
        {
            this.server.Reset();
            this.server.Given(Request.Create().UsingPost())
                .RespondWith(Response.Create().WithStatusCode(403)
                    .WithHeader("Content-Type", "application/json")
                    .WithBody("""{"statusCode":"403","error":"Unauthorized","message":"new row violates row-level security policy"}"""));

            var act = () => this.client.From(Bucket).UploadOrResume(Payload, FileName, new FileOptions());

            var thrown = (await act.Should().ThrowAsync<SupabaseStorageException>()).Which;
            using (new AssertionScope())
            {
                thrown.StatusCode.Should().Be(403);
                thrown.Content.Should().Contain("row-level security");
                this.Paths("PATCH").Should().BeEmpty("a session that was never created has nothing to patch");
            }
        }

        private void StubTusEndpoints()
        {
            var length = Payload.Length.ToString(CultureInfo.InvariantCulture);
            this.server.Given(Request.Create().UsingPost())
                .RespondWith(Response.Create().WithStatusCode(201)
                    .WithHeader("Location", $"{this.server.Url}{ResumablePath}/new-session")
                    .WithHeader("Tus-Resumable", "1.0.0")
                    .WithHeader("Upload-Offset", "0"));
            this.server.Given(Request.Create().UsingHead())
                .RespondWith(Response.Create().WithStatusCode(200)
                    .WithHeader("Tus-Resumable", "1.0.0")
                    .WithHeader("Upload-Offset", "0")
                    .WithHeader("Upload-Length", length));
            this.server.Given(Request.Create().UsingPatch())
                .RespondWith(Response.Create().WithStatusCode(204)
                    .WithHeader("Tus-Resumable", "1.0.0")
                    .WithHeader("Upload-Offset", length));
        }

        private IEnumerable<string> Paths(string method) =>
            this.server.LogEntries
                .Where(entry => entry.RequestMessage!.Method == method)
                .Select(entry => entry.RequestMessage!.Path);

        private string SentUploadMetadata() =>
            this.server.LogEntries.Single(entry => entry.RequestMessage!.Method == "POST").RequestMessage!.Headers!["Upload-Metadata"].ToString();
    }
#pragma warning restore CS0618
}
