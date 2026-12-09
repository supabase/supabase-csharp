using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using BirdMessenger;
using BirdMessenger.Collections;
using BirdMessenger.Events;
using BirdMessenger.Infrastructure;
using Supabase.Core.ClientIdentification;
using Supabase.Core.Diagnostics;
using Supabase.Core.Http;
using Supabase.Storage.Exceptions;
using Supabase.Storage.FileBuckets.Common;
using Supabase.Storage.RetryTransientFailures;

namespace Supabase.Storage.Extensions;

/// <summary>
/// Adapted from: https://gist.github.com/dalexsoto/9fd3c5bdbe9f61a717d47c5843384d11
/// </summary>
internal static class HttpClientProgress
{
    /// <summary>
    /// Buffer size for stream copies, matching the BCL's default <see cref="Stream.CopyTo(Stream)"/>
    /// size (80 KB). Kept just under the 85,000-byte Large Object Heap threshold so the buffer
    /// stays on the gen-0 heap. This is set to the default expected value.
    /// </summary>
    internal const int CopyBufferSize = 81920;


    public static async Task<MemoryStream> DownloadDataAsync(
        this HttpClient client,
        Uri uri,
        ClientOptions options,
        Dictionary<string, string>? headers = null,
        IProgress<float>? progress = null,
        CancellationToken cancellationToken = default(CancellationToken),
        IProgress<TransferProgress>? transferProgress = null
    )
    {
        var destination = new MemoryStream();
        using var activity = StorageInstrumentation.StartCallActivity(HttpMethod.Get, uri, StorageInstrumentation.DirectionDownload);
        HttpRequestMessage? sent = null;
        var startTimestamp = Stopwatch.GetTimestamp();
        int? statusCode = null;
        string? errorType = null;

        try
        {
            using (var response = await client.SendDownloadAsync(uri, headers, options, cancellationToken).ConfigureAwait(false))
            {
                sent = response.RequestMessage;
                statusCode = (int) response.StatusCode;
                activity.SetHttpResponseTags(statusCode.Value);

                if (!response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var errorResponse = ErrorResponse.TryParse(content);
                    var resolvedStatus = errorResponse?.StatusCode ?? (int) response.StatusCode;
                    errorType = resolvedStatus.ToString();
                    var e = new SupabaseStorageException(errorResponse?.Message ?? content)
                    {
                        Content = content,
                        Response = response,
                        StatusCode = resolvedStatus,
                        Code = errorResponse?.Code,
                    }.WithTraceIdOf(sent);

                    e.AddReason();
                    throw e;
                }

                var contentLength = response.Content.Headers.ContentLength;
                var reporter = TransferReporter.ForDownload(transferProgress, response);
                IProgress<long>? legacyProgress = progress is null || !contentLength.HasValue
                    ? null
                    : new Progress<long>(totalBytes => progress.Report(GetProgressPercentage(totalBytes, contentLength.Value)));
                // Stryker disable once Boolean : an earlier await left the caller's context
                using var download = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
                // Stryker disable once Boolean : an earlier await left the caller's context
                await download.CopyToAsync(
                    destination,
                    CopyBufferSize,
                    bytes =>
                    {
                        legacyProgress?.Report(bytes);
                        reporter.Report(bytes);
                    },
                    cancellationToken
                ).ConfigureAwait(false);

                if (destination.Length == 0)
                    reporter.Report(0);
            }

            return destination;
        }
        catch (Exception e) when (!(e is SupabaseStorageException))
        {
            errorType = e.GetType().FullName;
            e.WithTraceIdOf(sent);
            activity.SetFailure(e);
            throw;
        }
        finally
        {
            StorageInstrumentation.RecordTransfer(StorageInstrumentation.DirectionDownload, HttpMethod.Get, uri, destination.Length, statusCode, errorType, startTimestamp);
        }

        float GetProgressPercentage(float totalBytes, float currentBytes) =>
            (totalBytes / currentBytes) * 100f;
    }

    public static async Task<HttpResponseMessage> OpenDownloadAsync(
        this HttpClient client,
        Uri uri,
        Dictionary<string, string> headers,
        ClientOptions options,
        CancellationToken cancellationToken
    )
    {
        using var activity = StorageInstrumentation.StartCallActivity(HttpMethod.Get, uri, StorageInstrumentation.DirectionDownload);
        HttpRequestMessage? sent = null;
        var startTimestamp = Stopwatch.GetTimestamp();
        int? statusCode = null;
        string? errorType = null;

        try
        {
            var response = await client.SendDownloadAsync(uri, headers, options, cancellationToken).ConfigureAwait(false);
            sent = response.RequestMessage;
            statusCode = (int) response.StatusCode;
            activity.SetHttpResponseTags(statusCode.Value);

            if (response.IsSuccessStatusCode)
                return response;

            // Stryker disable once Boolean : an earlier await left the caller's context
            var error = (await HandleResponseError(response).ConfigureAwait(false)).WithTraceIdOf(sent);
            errorType = error.StatusCode.ToString();
            throw error;
        }
        catch (Exception e) when (!(e is SupabaseStorageException))
        {
            errorType = e.GetType().FullName;
            e.WithTraceIdOf(sent);
            activity.SetFailure(e);
            throw;
        }
        finally
        {
            StorageInstrumentation.RecordTransfer(StorageInstrumentation.DirectionDownload, HttpMethod.Get, uri, null, statusCode, errorType, startTimestamp);
        }
    }

    private static Task<HttpResponseMessage> SendDownloadAsync(this HttpClient client, Uri uri, Dictionary<string, string>? headers, ClientOptions options, CancellationToken cancellationToken) =>
        RetryExecutor.SendAsync(client, () => BuildDownloadRequest(uri, headers), RequestRetry.For(options), null, StorageInstrumentation.Attempts, options.TracePropagation, options.Logger, options.TimeProvider, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

    private static HttpRequestMessage BuildDownloadRequest(Uri uri, Dictionary<string, string>? headers)
    {
        var message = new HttpRequestMessage(HttpMethod.Get, uri);

        if (headers != null)
        {
            foreach (var header in headers)
            {
                message.Headers.Add(header.Key, header.Value);
            }
        }

        message.Headers.AddClientInfo(typeof(Client));
        return message;
    }

    private static async Task CopyToAsync(
        this Stream source,
        Stream destination,
        int bufferSize,
        Action<long> onBytesCopied,
        CancellationToken cancellationToken = default(CancellationToken)
    )
    {
        if (bufferSize < 0)
            throw new ArgumentOutOfRangeException(nameof(bufferSize));
        if (source is null)
            throw new ArgumentNullException(nameof(source));
        if (!source.CanRead)
            throw new InvalidOperationException($"'{nameof(source)}' is not readable.");
        if (destination == null)
            throw new ArgumentNullException(nameof(destination));
        if (!destination.CanWrite)
            throw new InvalidOperationException($"'{nameof(destination)}' is not writable.");

        var buffer = new byte[bufferSize];
        long totalBytesRead = 0;
        int bytesRead;

        while (
            (
                bytesRead = await source
                    .ReadAsync(buffer, 0, buffer.Length, cancellationToken)
                    .ConfigureAwait(false)
            ) != 0
        )
        {
            await destination
                .WriteAsync(buffer, 0, bytesRead, cancellationToken)
                .ConfigureAwait(false);
            totalBytesRead += bytesRead;
            onBytesCopied(totalBytesRead);
        }
    }

    public static async Task<HttpResponseMessage> UploadFileAsync(
        this HttpClient client,
        Uri uri,
        string filePath,
        Dictionary<string, string>? headers = null,
        Progress<float>? progress = null,
        CancellationToken cancellationToken = default,
        TracePropagation tracePropagation = TracePropagation.Enabled,
        IProgress<TransferProgress>? transferProgress = null,
        HttpMethod? method = null
    )
    {
        using var fileStream = new FileStream(filePath, mode: FileMode.Open, FileAccess.Read);
        return await UploadAsync(client, uri, fileStream, headers, progress, cancellationToken, tracePropagation, transferProgress, method).ConfigureAwait(false);
    }

    public static Task<HttpResponseMessage> UploadBytesAsync(
        this HttpClient client,
        Uri uri,
        byte[] data,
        Dictionary<string, string>? headers = null,
        Progress<float>? progress = null,
        CancellationToken cancellationToken = default,
        TracePropagation tracePropagation = TracePropagation.Enabled,
        IProgress<TransferProgress>? transferProgress = null,
        HttpMethod? method = null
    )
    {
        var stream = new MemoryStream(data);
        return UploadAsync(client, uri, stream, headers, progress, cancellationToken, tracePropagation, transferProgress, method);
    }

    public static async Task<HttpResponseMessage> UploadAsync(
        this HttpClient client,
        Uri uri,
        Stream stream,
        Dictionary<string, string>? headers = null,
        Progress<float>? progress = null,
        CancellationToken cancellationToken = default,
        TracePropagation tracePropagation = TracePropagation.Enabled,
        IProgress<TransferProgress>? transferProgress = null,
        HttpMethod? method = null
    )
    {
        method ??= HttpMethod.Post;
        var bytes = stream.Length;
        var reporter = new TransferReporter(transferProgress, bytes);
        var content = new ProgressableStreamContent(stream, 4096, progress, reporter);
        var request = new HttpRequestMessage(method, uri) { Content = content };

        if (headers != null)
        {
            foreach (var header in headers)
            {
                if (header.Key.Contains("content"))
                    content.Headers.Add(header.Key, header.Value);
                else
                    request.Headers.Add(header.Key, header.Value);
            }
        }

        using var activity = StorageInstrumentation.StartHttpActivity(method, uri, StorageInstrumentation.DirectionUpload);
        request.Headers.AddClientInfo(typeof(Client));
        TraceContext.Inject(request.Headers, tracePropagation);
        var startTimestamp = Stopwatch.GetTimestamp();
        int? statusCode = null;
        string? errorType = null;

        try
        {
            var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            statusCode = (int) response.StatusCode;
            activity.SetHttpResponseTags(statusCode.Value);

            if (!response.IsSuccessStatusCode)
            {
                var httpContent = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                var errorResponse = ErrorResponse.TryParse(httpContent);
                var resolvedStatus = errorResponse?.StatusCode ?? (int) response.StatusCode;
                errorType = resolvedStatus.ToString();
                var e = new SupabaseStorageException(errorResponse?.Message ?? httpContent)
                {
                    Content = httpContent,
                    Response = response,
                    StatusCode = resolvedStatus,
                    Code = errorResponse?.Code,
                }.WithTraceIdOf(request);

                e.AddReason();
                throw e;
            }

            return response;
        }
        catch (Exception e) when (!(e is SupabaseStorageException))
        {
            errorType = e.GetType().FullName;
            e.WithTraceIdOf(request);
            activity.SetFailure(e);
            throw;
        }
        finally
        {
            reporter.Close();
            StorageInstrumentation.RecordTransfer(StorageInstrumentation.DirectionUpload, method, uri, bytes, statusCode, errorType, startTimestamp);
        }
    }

    public static async Task<HttpResponseMessage> UploadOrContinueFileAsync(
        this HttpClient client,
        Uri uri,
        string filePath,
        MetadataCollection metadata,
        Dictionary<string, string>? headers = null,
        Progress<float>? progress = null,
        CancellationToken cancellationToken = default,
        TracePropagation tracePropagation = TracePropagation.Enabled,
        IProgress<TransferProgress>? transferProgress = null
    )
    {
        using var fileStream = new FileStream(filePath, mode: FileMode.Open, FileAccess.Read);
        return await ResumableUploadAsync(
            client,
            uri,
            fileStream,
            metadata,
            headers,
            progress,
            cancellationToken,
            tracePropagation,
            transferProgress
        ).ConfigureAwait(false);
    }

    public static Task<HttpResponseMessage> UploadOrContinueByteAsync(
        this HttpClient client,
        Uri uri,
        byte[] data,
        MetadataCollection metadata,
        Dictionary<string, string>? headers = null,
        Progress<float>? progress = null,
        CancellationToken cancellationToken = default,
        TracePropagation tracePropagation = TracePropagation.Enabled,
        IProgress<TransferProgress>? transferProgress = null
    )
    {
        var stream = new MemoryStream(data);
        return ResumableUploadAsync(
            client,
            uri,
            stream,
            metadata,
            headers,
            progress,
            cancellationToken,
            tracePropagation,
            transferProgress
        );
    }

    private static async Task<HttpResponseMessage> ResumableUploadAsync(
        this HttpClient client,
        Uri uri,
        Stream fileStream,
        MetadataCollection metadata,
        Dictionary<string, string>? headers = null,
        IProgress<float>? progress = null,
        CancellationToken cancellationToken = default,
        TracePropagation tracePropagation = TracePropagation.Enabled,
        IProgress<TransferProgress>? transferProgress = null
    )
    {
        if (fileStream == null)
            throw new ArgumentNullException(nameof(fileStream));

        if (fileStream.Position != 0 && fileStream.CanSeek)
        {
            fileStream.Seek(0, SeekOrigin.Begin);
        }

        // Copied and validated up front, not in AddHeaders: BirdMessenger swallows exceptions from that
        // callback, and the caller's dictionary can change during a long upload.
        var uploadHeaders = new HttpRequestMessage().Headers;
        if (headers != null)
        {
            foreach (var header in headers)
            {
                uploadHeaders.Add(header.Key, header.Value);
            }
        }

        // The resumable (TUS) upload is several HTTP requests (create + patched chunks) driven by
        // BirdMessenger, so this is one operation span for the whole transfer rather than a span
        // per underlying request.
        var bytes = fileStream.CanSeek ? fileStream.Length : (long?) null;
        var reporter = new TransferReporter(transferProgress, bytes);
        var traceId = OriginatedTraceIds.NewTraceId();
        string? sentTraceId = null;
        using var activity = StorageInstrumentation.StartHttpActivity(HttpMethod.Post, uri, StorageInstrumentation.DirectionUpload);
        var startTimestamp = Stopwatch.GetTimestamp();
        int? statusCode = null;
        string? errorType = null;

        try
        {
            var cacheKey =
                $"{metadata["bucketName"]}/{metadata["objectName"]}/{metadata["contentType"]}";

            // An empty upload is complete once created, so it never resumes and BirdMessenger sends no PATCH.
            var empty = fileStream.Length == 0;
            string? upload = null;
            if (!empty)
                UploadMemoryCache.TryGet(cacheKey, out upload);
            Uri? fileLocation = null;
            if (upload == null)
            {
                var createOption = new TusCreateRequestOption()
                {
                    Endpoint = uri,
                    Metadata = metadata,
                    UploadLength = fileStream.Length,
                    OnPreSendRequestAsync = AddHeaders,
                };

                try
                {
                    var responseCreate = await client.TusCreateAsync(
                        createOption,
                        cancellationToken
                    ).ConfigureAwait(false);

                    if (empty)
                    {
                        reporter.Report(0);
                        statusCode = (int) responseCreate.OriginResponseMessage.StatusCode;
                        activity.SetHttpResponseTags(statusCode.Value);
                        return responseCreate.OriginResponseMessage;
                    }

                    fileLocation = responseCreate.FileLocation;
                    UploadMemoryCache.Set(cacheKey, fileLocation.ToString());
                }
                catch (TusException error) when (error.OriginHttpResponse != null)
                {
                    statusCode = (int) error.OriginHttpResponse.StatusCode;
                    errorType = statusCode.Value.ToString();
                    activity.SetHttpResponseTags(statusCode.Value);
                    throw (await HandleResponseError(error).ConfigureAwait(false)).WithTraceId(sentTraceId);
                }
            }

            if (upload != null)
                fileLocation = new Uri(upload);

            // BirdMessenger reports chunk failures only through OnFailedAsync, and stops quietly on cancel.
            Exception? failure = null;
            var patchOption = new TusPatchRequestOption
            {
                FileLocation = fileLocation,
                Stream = fileStream,
                UploadBufferSize = 6 * 1024 * 1024,
                UploadType = UploadType.Chunk,
                OnProgressAsync = x => ReportProgressAsync(progress, reporter, x),
                OnCompletedAsync = _ =>
                {
                    UploadMemoryCache.Remove(cacheKey);
                    return Task.CompletedTask;
                },
                OnFailedAsync = x =>
                {
                    failure = x.Exception;
                    return Task.CompletedTask;
                },
                OnPreSendRequestAsync = AddHeaders,
            };

            var responsePatch = await client.TusPatchAsync(patchOption, cancellationToken).ConfigureAwait(false);
            if (failure != null && !(failure is TusException { OriginHttpResponse: not null }))
                ExceptionDispatchInfo.Capture(failure).Throw();
            if (responsePatch.UploadedSize != fileStream.Length)
                cancellationToken.ThrowIfCancellationRequested();

            statusCode = (int) responsePatch.OriginResponseMessage.StatusCode;
            activity.SetHttpResponseTags(statusCode.Value);

            if (failure == null && responsePatch.OriginResponseMessage.IsSuccessStatusCode)
                return responsePatch.OriginResponseMessage;

            errorType = statusCode.Value.ToString();
            throw (await HandleResponseError(responsePatch.OriginResponseMessage).ConfigureAwait(false)).WithTraceId(sentTraceId);
        }
        catch (Exception e) when (!(e is SupabaseStorageException))
        {
            errorType = e.GetType().FullName;
            e.WithTraceId(sentTraceId);
            activity.SetFailure(e);
            // BirdMessenger reports a missing header, such as Location on the create reply, with a
            // TusException that has no response.
            if (e is TusException tus)
                throw new SupabaseStorageException($"The resumable upload failed: {tus.Message}.", tus).WithTraceId(sentTraceId);
            throw;
        }
        finally
        {
            StorageInstrumentation.RecordTransfer(StorageInstrumentation.DirectionUpload, HttpMethod.Post, uri, bytes, statusCode, errorType, startTimestamp);
        }

        Task AddHeaders(PreSendRequestEvent preSend)
        {
            foreach (var header in uploadHeaders)
                preSend.HttpRequestMsg.Headers.Add(header.Key, header.Value);
            preSend.HttpRequestMsg.Headers.AddClientInfo(typeof(Client));
            TraceContext.Inject(preSend.HttpRequestMsg, uri, tracePropagation, traceId);
            sentTraceId = preSend.HttpRequestMsg.Headers.TraceId();

            return Task.CompletedTask;
        }
    }

    private static Task ReportProgressAsync(
        IProgress<float>? progress,
        TransferReporter reporter,
        UploadProgressEvent progressInfo
    )
    {
        reporter.Report(progressInfo.UploadedSize);

        if (progress == null || progressInfo.TotalSize == null)
            return Task.CompletedTask;

        var uploadedProgress = (float) progressInfo.UploadedSize / progressInfo.TotalSize.Value * 100f;
        progress.Report(uploadedProgress);

        return Task.CompletedTask;
    }

    private static async Task<SupabaseStorageException> HandleResponseError(
        HttpResponseMessage response
    )
    {
        var httpContent = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        var errorResponse = ErrorResponse.TryParse(httpContent);
        var error = new SupabaseStorageException(errorResponse?.Message ?? httpContent)
        {
            Content = httpContent,
            Response = response,
            StatusCode = errorResponse?.StatusCode ?? (int) response.StatusCode,
            Code = errorResponse?.Code,
        };
        error.AddReason();

        return error;
    }

    private static async Task<SupabaseStorageException> HandleResponseError(
        TusException response
    )
    {
        var httpContent = await response.OriginHttpResponse.Content.ReadAsStringAsync().ConfigureAwait(false);
        var errorResponse = ErrorResponse.TryParse(httpContent);
        var error = new SupabaseStorageException(httpContent)
        {
            Content = httpContent,
            Response = response.OriginHttpResponse,
            StatusCode = (int) response.OriginHttpResponse.StatusCode,
            Code = errorResponse?.Code,
        };
        error.AddReason();

        return error;
    }
}
