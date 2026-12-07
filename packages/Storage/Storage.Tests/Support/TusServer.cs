using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WireMock;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using WireMock.Types;
using WireMock.Util;

namespace Storage.Tests.Support;

/// <summary>
/// A tus 1.0.0 server that answers like the Supabase one: it creates uploads, tracks their offsets, accepts chunks at the offset
/// it holds, and commits the object when the last byte arrives. A test queues replies to make the next request of a method fail.
/// </summary>
public sealed class TusServer : IDisposable
{
    public const string ObjectId = "object-1";
    public const string VersionId = "version-1";

    private readonly WireMockServer server = WireMockServer.Start();
    private readonly ConcurrentDictionary<string, Upload> uploads = new();
    private readonly ConcurrentDictionary<string, ConcurrentQueue<(int Status, string Body)>> queuedReplies = new();
    private readonly ConcurrentDictionary<(string Method, int Number), (int Status, string Body)> repliesAt = new();
    private readonly ConcurrentDictionary<(string Method, int Number), bool> lostResponses = new();
    private readonly ConcurrentDictionary<string, int> counts = new();
    private int created;
    private int chunksReceived;

    public TusServer()
    {
        this.server.Given(Request.Create().WithPath("/storage/v1/upload/resumable", "/storage/v1/upload/resumable/sign").UsingPost())
            .RespondWith(Response.Create().WithCallback(this.Create));
        this.server.Given(Request.Create().WithPath("/storage/v1/upload/resumable/*").UsingAnyMethod())
            .RespondWith(Response.Create().WithCallback(this.Serve));
    }

    public string StorageUrl => $"{this.server.Url}/storage/v1";

    public bool CommitsObjects { get; set; } = true;

    public string? UploadUrlAuthority { get; set; }

    public bool AnnouncesCompletion { get; set; } = true;

    public TaskCompletionSource<bool>? HoldsChunksUntil { get; set; }

    public IReadOnlyList<LoggedRequest> Requests => this.server.LogEntries
        .Select(entry => new LoggedRequest(
            entry.RequestMessage!.Method,
            entry.RequestMessage.Path,
            entry.RequestMessage.Headers!.ToDictionary(header => header.Key, header => header.Value.ToString(), StringComparer.OrdinalIgnoreCase),
            entry.RequestMessage.BodyAsBytes?.Length ?? 0))
        .ToList();

    public IReadOnlyList<LoggedRequest> Of(string method) => this.Requests.Where(request => request.Method == method).ToList();

    public int ChunksReceived => Volatile.Read(ref this.chunksReceived);

    public long OffsetOfTheOnlyUpload => this.uploads.Values.Single().Offset;

    public void ReplyNext(string method, int status, string body = "") =>
        this.queuedReplies.GetOrAdd(method, _ => new ConcurrentQueue<(int, string)>()).Enqueue((status, body));

    public void ReplyAt(string method, int number, int status, string body = "") => this.repliesAt[(method, number)] = (status, body);

    public void LoseTheResponseAt(string method, int number) => this.lostResponses[(method, number)] = true;

    public void RewindTheOnlyUpload(long offset) => this.uploads.Values.Single().Offset = offset;

    public void ExpireUploads() => this.uploads.Clear();

    public void Dispose() => this.server.Stop();

    private ResponseMessage Create(IRequestMessage request) => this.Answer("POST", () => this.CreateUpload(request));

    private ResponseMessage Serve(IRequestMessage request) => this.Answer(request.Method, () => this.ServeUpload(request));

    private ResponseMessage Answer(string method, Func<ResponseMessage> handle)
    {
        var number = this.counts.AddOrUpdate(method, 1, (_, count) => count + 1);
        if (this.repliesAt.TryGetValue((method, number), out var at))
            return Plain(at.Status, at.Body);

        if (this.Queued(method) is { } queued)
            return queued;

        var response = handle();
        return this.lostResponses.ContainsKey((method, number)) ? Plain(500, "The response was lost") : response;
    }

    private ResponseMessage CreateUpload(IRequestMessage request)
    {
        var length = long.Parse(request.Headers!["Upload-Length"][0], CultureInfo.InvariantCulture);
        var id = $"upload-{Interlocked.Increment(ref this.created)}";
        this.uploads[id] = new Upload(length);
        var response = Tus(201);
        response.AddHeader("Location", $"{this.UploadUrlAuthority ?? this.server.Url}/storage/v1/upload/resumable/{id}");
        if (length == 0)
            this.Commit(response);

        return response;
    }

    private ResponseMessage ServeUpload(IRequestMessage request)
    {
        var id = request.Path.Split('/').Last();
        if (!this.uploads.TryGetValue(id, out var upload))
            return Plain(404, "Not found");

        return request.Method switch
        {
            "HEAD" => this.Head(upload),
            "PATCH" => this.Patch(request, upload),
            _ => this.Delete(id),
        };
    }

    private ResponseMessage Head(Upload upload)
    {
        var response = Tus(200);
        response.AddHeader("Upload-Offset", upload.Offset.ToString(CultureInfo.InvariantCulture));
        response.AddHeader("Upload-Length", upload.Length.ToString(CultureInfo.InvariantCulture));
        if (upload.Offset == upload.Length && this.CommitsObjects)
            AddObjectIds(response);

        return response;
    }

    private ResponseMessage Patch(IRequestMessage request, Upload upload)
    {
        Interlocked.Increment(ref this.chunksReceived);
        this.HoldsChunksUntil?.Task.Wait();
        if (long.Parse(request.Headers!["Upload-Offset"][0], CultureInfo.InvariantCulture) != upload.Offset)
            return Plain(409, "Upload-Offset conflict");

        upload.Offset += request.BodyAsBytes?.Length ?? 0;
        var response = Tus(204);
        response.AddHeader("Upload-Offset", upload.Offset.ToString(CultureInfo.InvariantCulture));
        if (upload.Offset == upload.Length)
            this.Commit(response);

        return response;
    }

    private ResponseMessage Delete(string id)
    {
        this.uploads.TryRemove(id, out _);
        return Tus(204);
    }

    private void Commit(ResponseMessage response)
    {
        if (this.AnnouncesCompletion)
            response.AddHeader("Tus-Complete", "1");

        if (this.CommitsObjects)
            AddObjectIds(response);
    }

    private static void AddObjectIds(ResponseMessage response)
    {
        response.AddHeader("Supabase-Object-Id", ObjectId);
        response.AddHeader("Supabase-Object-Version-Id", VersionId);
    }

    private ResponseMessage? Queued(string method) =>
        this.queuedReplies.TryGetValue(method, out var replies) && replies.TryDequeue(out var reply) ? Plain(reply.Status, reply.Body) : null;

    private static ResponseMessage Tus(int status)
    {
        var response = new ResponseMessage { StatusCode = status };
        response.AddHeader("Tus-Resumable", "1.0.0");
        return response;
    }

    private static ResponseMessage Plain(int status, string body)
    {
        var response = Tus(status);
        response.AddHeader("Content-Type", "text/plain");
        response.BodyData = new BodyData { DetectedBodyType = BodyType.String, BodyAsString = body };
        return response;
    }

    private sealed class Upload(long length)
    {
        public long Length { get; } = length;

        public long Offset { get; set; }
    }

    public sealed record LoggedRequest(string Method, string Path, IReadOnlyDictionary<string, string> Headers, int BodyLength);
}
