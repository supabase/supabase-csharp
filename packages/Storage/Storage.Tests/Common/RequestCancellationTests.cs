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
    private const string UploadUrlBody = @"{""url"":""/object/upload/sign/photos/folder/a.png?token=t""}";
    private const string SignedUrlBody = @"{""signedURL"":""/object/sign/photos/folder/a.png?token=t"",""path"":""folder/a.png""}";

    private static readonly string LocalFile = Path.Combine(AppContext.BaseDirectory, "Assets", "supabase-csharp.png");
    private static readonly UploadSignedUrl SignedUpload = new(new Uri("http://localhost/storage/v1/object/upload/sign/photos/folder/a.png?token=t"), "t", Key);

    private delegate Task Request(Client client, CancellationToken cancellationToken);

    private static IEnumerable<object[]> Requests() =>
        new (string Name, string Body, Request Send)[]
        {
            ("ListBucketsAsync", "null", (client, token) => client.ListBucketsAsync(token)),
            ("GetBucketAsync", "null", (client, token) => client.GetBucketAsync(Bucket, token)),
            ("CreateBucketAsync", "null", (client, token) => client.CreateBucketAsync(Bucket, cancellationToken: token)),
            ("UpdateBucketAsync", "null", (client, token) => client.UpdateBucketAsync(Bucket, cancellationToken: token)),
            ("EmptyBucketAsync", "null", (client, token) => client.EmptyBucketAsync(Bucket, token)),
            ("DeleteBucketAsync", "null", (client, token) => client.DeleteBucketAsync(Bucket, token)),
            ("CreateSignedUrlAsync", SignedUrlBody, (client, token) => client.From(Bucket).CreateSignedUrlAsync(Key, 60, cancellationToken: token)),
            ("CreateSignedUrlsAsync", $"[{SignedUrlBody}]", (client, token) => client.From(Bucket).CreateSignedUrlsAsync([Key], 60, cancellationToken: token)),
            ("ListAsync", "[]", (client, token) => client.From(Bucket).ListAsync(cancellationToken: token)),
            ("InfoAsync", "null", (client, token) => client.From(Bucket).InfoAsync(Key, token)),
            ("ExistsAsync", "null", (client, token) => client.From(Bucket).ExistsAsync(Key, token)),
            ("MoveAsync", "{}", (client, token) => client.From(Bucket).MoveAsync(Key, "folder/b.png", cancellationToken: token)),
            ("CopyAsync", "{}", (client, token) => client.From(Bucket).CopyAsync(Key, "folder/b.png", cancellationToken: token)),
            ("RemoveAsync a path", "[]", (client, token) => client.From(Bucket).RemoveAsync(Key, token)),
            ("RemoveAsync paths", "[]", (client, token) => client.From(Bucket).RemoveAsync([Key], token)),
            ("UpdateAsync bytes", "{}", (client, token) => client.From(Bucket).UpdateAsync([1], Key, cancellationToken: token)),
            ("UpdateAsync a local file", "{}", (client, token) => client.From(Bucket).UpdateAsync(LocalFile, Key, cancellationToken: token)),
            ("UploadToSignedUrlAsync bytes", "{}", (client, token) => client.From(Bucket).UploadToSignedUrlAsync([1], SignedUpload, cancellationToken: token)),
            ("UploadToSignedUrlAsync a local file", "{}", (client, token) => client.From(Bucket).UploadToSignedUrlAsync(LocalFile, SignedUpload, cancellationToken: token)),
            ("CreateUploadSignedUrlAsync", UploadUrlBody, (client, token) => client.From(Bucket).CreateUploadSignedUrlAsync(Key, token)),
        }.Select(request => new object[] { request.Name, request.Body, request.Send });

#pragma warning disable CS0618 // pins the still-shipping obsolete members until they are removed in v9
    private static IEnumerable<object[]> ObsoleteRequests() =>
        new (string Name, string Body, Request Send)[]
        {
            ("ListBuckets", "null", (client, _) => client.ListBuckets()),
            ("GetBucket", "null", (client, _) => client.GetBucket(Bucket)),
            ("CreateBucket", "null", (client, _) => client.CreateBucket(Bucket)),
            ("UpdateBucket", "null", (client, _) => client.UpdateBucket(Bucket)),
            ("EmptyBucket", "null", (client, _) => client.EmptyBucket(Bucket)),
            ("DeleteBucket", "null", (client, _) => client.DeleteBucket(Bucket)),
            ("CreateSignedUrl", SignedUrlBody, (client, _) => client.From(Bucket).CreateSignedUrl(Key, 60)),
            ("CreateSignedUrls", $"[{SignedUrlBody}]", (client, _) => client.From(Bucket).CreateSignedUrls([Key], 60)),
            ("List", "[]", (client, _) => client.From(Bucket).List()),
            ("Info", "null", (client, _) => client.From(Bucket).Info(Key)),
            ("Move", "{}", (client, _) => client.From(Bucket).Move(Key, "folder/b.png")),
            ("Copy", "{}", (client, _) => client.From(Bucket).Copy(Key, "folder/b.png")),
            ("Remove a path", "[]", (client, _) => client.From(Bucket).Remove(Key)),
            ("Remove paths", "[]", (client, _) => client.From(Bucket).Remove([Key])),
            ("Update bytes", "{}", (client, _) => client.From(Bucket).Update([1], Key)),
            ("Update a local file", "{}", (client, _) => client.From(Bucket).Update(LocalFile, Key)),
            ("UploadToSignedUrl bytes", "{}", (client, _) => client.From(Bucket).UploadToSignedUrl([1], SignedUpload)),
            ("UploadToSignedUrl a local file", "{}", (client, _) => client.From(Bucket).UploadToSignedUrl(LocalFile, SignedUpload)),
            ("CreateUploadSignedUrl", UploadUrlBody, (client, _) => client.From(Bucket).CreateUploadSignedUrl(Key)),
        }.Select(request => new object[] { request.Name, request.Body, request.Send });
#pragma warning restore CS0618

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
    [DynamicData(nameof(ObsoleteRequests))]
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
