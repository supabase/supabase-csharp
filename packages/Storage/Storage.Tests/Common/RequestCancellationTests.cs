using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Storage;
using Supabase.TestSupport;

namespace Storage.Tests.Common;

/// <summary>
/// Contract tests for cancelling a bucket or file request while it is in flight.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class RequestCancellationTests
{
    private const string Bucket = "photos";
    private const string Key = "folder/a.png";
    private const string SignedUrlBody = @"{""signedURL"":""/object/sign/photos/folder/a.png?token=t"",""path"":""folder/a.png""}";

    private static readonly string LocalFile = Path.Combine(AppContext.BaseDirectory, "Assets", "supabase-csharp.png");
    private static readonly UploadSignedUrl SignedUpload = new(new Uri("http://localhost/storage/v1/object/upload/sign/photos/folder/a.png?token=t"), "t", Key);

    private delegate Task Request(Client client, CancellationToken cancellationToken);

    private static IEnumerable<object[]> Requests() =>
        new (string Name, string Body, Request Send)[]
        {
            ("ListBuckets", "null", (client, token) => client.ListBuckets(token)),
            ("GetBucket", "null", (client, token) => client.GetBucket(Bucket, token)),
            ("CreateBucket", "null", (client, token) => client.CreateBucket(Bucket, null, token)),
            ("UpdateBucket", "null", (client, token) => client.UpdateBucket(Bucket, null, token)),
            ("EmptyBucket", "null", (client, token) => client.EmptyBucket(Bucket, token)),
            ("DeleteBucket", "null", (client, token) => client.DeleteBucket(Bucket, token)),
            ("CreateSignedUrl", SignedUrlBody, (client, token) => client.From(Bucket).CreateSignedUrl(Key, 60, null, null, token)),
            ("CreateSignedUrls", $"[{SignedUrlBody}]", (client, token) => client.From(Bucket).CreateSignedUrls([Key], 60, null, token)),
            ("List", "[]", (client, token) => client.From(Bucket).List("", null, token)),
            ("Info", "null", (client, token) => client.From(Bucket).Info(Key, token)),
            ("Move", "{}", (client, token) => client.From(Bucket).Move(Key, "folder/b.png", null, token)),
            ("Copy", "{}", (client, token) => client.From(Bucket).Copy(Key, "folder/b.png", null, token)),
            ("Remove a path", "[]", (client, token) => client.From(Bucket).Remove(Key, token)),
            ("Remove paths", "[]", (client, token) => client.From(Bucket).Remove([Key], token)),
            ("Update bytes", "{}", (client, token) => client.From(Bucket).Update([1], Key, null, null, token)),
            ("Update a local file", "{}", (client, token) => client.From(Bucket).Update(LocalFile, Key, null, null, token)),
            ("UploadToSignedUrl bytes", "{}", (client, token) => client.From(Bucket).UploadToSignedUrl([1], SignedUpload, null, null, true, token)),
            ("UploadToSignedUrl a local file", "{}", (client, token) => client.From(Bucket).UploadToSignedUrl(LocalFile, SignedUpload, null, null, true, token)),
            ("CreateUploadSignedUrl", @"{""url"":""/object/upload/sign/photos/folder/a.png?token=t""}", (client, token) => client.From(Bucket).CreateUploadSignedUrl(Key, token)),
        }.Select(request => new object[] { request.Name, request.Body, request.Send });

    [TestMethod]
    [DynamicData(nameof(Requests))]
    public async Task Requests_ShouldStop_GivenTheTokenIsCancelledInFlight(string name, string body, object request)
    {
        using var cancellation = new CancellationTokenSource();
        using var http = new HttpClient(new CancelledInFlight(cancellation));
        await FluentActions.Awaiting(() => Send(request, http, cancellation.Token))
            .Should().ThrowAsync<OperationCanceledException>($"{name} hands its token to the request");
    }

    [TestMethod]
    [DynamicData(nameof(Requests))]
    public void Requests_ShouldComplete_GivenACallerBlockingOnThem(string name, string body, object request)
    {
        using var http = new HttpClient(new AnsweredLater(body));
        BlockingCaller.Completes(() => Send(request, http, CancellationToken.None))
            .Should().BeTrue($"{name} never resumes on the caller's synchronization context");
    }

    private static Task Send(object request, HttpClient http, CancellationToken cancellationToken) =>
        ((Request) request)(new Client("http://localhost/storage/v1", new ClientOptions { HttpRequestClient = http, HttpUploadClient = http },
            new Dictionary<string, string> { { "Authorization", "Bearer test-key" } }), cancellationToken);

    private sealed class CancelledInFlight(CancellationTokenSource cancellation) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellation.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    private sealed class AnsweredLater(string body) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(1, cancellationToken).ConfigureAwait(false);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
        }
    }
}
