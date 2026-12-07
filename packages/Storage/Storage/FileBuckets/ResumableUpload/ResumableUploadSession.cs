using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Diagnostics;
using Supabase.Core.Http;
using Supabase.Storage.Exceptions;
using Supabase.Storage.FileBuckets.Common;

namespace Supabase.Storage.FileBuckets.ResumableUpload;

internal sealed record ResumableUploadPlan
{
    public required string UploadId { get; init; }

    public required Stream Source { get; init; }

    public bool OwnsSource { get; init; }

    public required string BucketId { get; init; }

    public required string ObjectPath { get; init; }

    public bool Upsert { get; init; }

    public required IReadOnlyDictionary<string, string> Metadata { get; init; }

    public Uri? UploadUrl { get; init; }

    public required ResumableUploadOptions Options { get; init; }
}

internal sealed class ResumableUploadSession : IResumableUpload
{
    private static readonly TimeSpan TerminationTimeout = TimeSpan.FromSeconds(30);

    private readonly object gate = new();
    private readonly TaskCompletionSource<ResumableUploadResult> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ResumableUploadPlan plan;
    private readonly ResumableUploadWire wire;
    private readonly IResumableUploadStore store;
    private readonly TimeProvider timeProvider;
    private readonly TransferReporter reporter;
    private readonly Uri endpoint;
    private readonly bool signed;
    private readonly long size;
    private readonly CancellationTokenRegistration registration;

    private TaskCompletionSource<object?> resumeSignal = NewSignal();
    private TaskCompletionSource<object?> parked = NewSignal();
    private CancellationTokenSource attempt = new();
    private ResumableUploadState state = ResumableUploadState.Running;
    private bool cancelRequested;
    private Uri? uploadUrl;
    private Uri? freshUpload;
    private long? lastReported;
    private int retries;
    private long? firstFailure;

    public ResumableUploadSession(
        ResumableUploadPlan plan,
        ResumableUploadWire wire,
        IResumableUploadStore store,
        TimeProvider timeProvider,
        TransferReporter reporter,
        Uri endpoint,
        bool signed,
        CancellationToken cancellationToken)
    {
        this.plan = plan;
        this.wire = wire;
        this.store = store;
        this.timeProvider = timeProvider;
        this.reporter = reporter;
        this.endpoint = endpoint;
        this.signed = signed;
        this.size = plan.Source.Length;
        this.uploadUrl = plan.UploadUrl;
        this.registration = cancellationToken.Register(() => _ = this.CancelAsync());
        _ = Task.Run(this.RunAsync, CancellationToken.None);
    }

    public string UploadId => this.plan.UploadId;

    public ResumableUploadState State
    {
        get
        {
            lock (this.gate)
                return this.state;
        }
    }

    public Task<ResumableUploadResult> Completion => this.completion.Task;

    public async Task PauseAsync()
    {
        Task parkedOrDone;
        lock (this.gate)
        {
            if (this.state != ResumableUploadState.Running)
                return;

            this.state = ResumableUploadState.Paused;
            this.attempt.Cancel();
            parkedOrDone = Task.WhenAny(this.parked.Task, this.completion.Task);
        }

        await parkedOrDone.ConfigureAwait(false);
    }

    public void Resume()
    {
        lock (this.gate)
        {
            if (this.state == ResumableUploadState.Paused)
                this.ContinueFromPause();
        }
    }

    public async Task CancelAsync()
    {
        lock (this.gate)
        {
            this.cancelRequested = true;
            this.attempt.Cancel();
            this.resumeSignal.TrySetResult(null);
        }

        await Task.WhenAny(this.completion.Task).ConfigureAwait(false);
    }

    private void ContinueFromPause()
    {
        this.state = ResumableUploadState.Running;
        this.parked.TrySetResult(null);
        this.resumeSignal.TrySetResult(null);
        this.resumeSignal = NewSignal();
        this.parked = NewSignal();
    }

    private static TaskCompletionSource<object?> NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    // Stryker disable Boolean : the upload runs on the thread pool, where there is no context to resume on
    private async Task RunAsync()
    {
        using var activity = StorageInstrumentation.StartHttpActivity(HttpMethod.Post, this.endpoint, StorageInstrumentation.DirectionUpload);
        var startTimestamp = Stopwatch.GetTimestamp();
        string? errorType = null;
        try
        {
            var result = await this.DriveAsync().ConfigureAwait(false);
            this.CleanUp();
            this.Succeed(result);
        }
        catch (Exception e)
        {
            errorType = e.GetType().FullName;
            activity.SetFailure(e);
            this.CleanUp();
            await this.FailAsync(e).ConfigureAwait(false);
        }
        finally
        {
            StorageInstrumentation.RecordTransfer(StorageInstrumentation.DirectionUpload, HttpMethod.Post, this.endpoint, this.size, null, errorType, startTimestamp);
        }
    }

    // Stryker disable Boolean : the upload runs on the thread pool, where there is no context to resume on
    private async Task<ResumableUploadResult> DriveAsync()
    {
        while (true)
        {
            var token = await this.WaitUntilRunningAsync().ConfigureAwait(false);
            Exception failure;
            try
            {
                return await this.AttemptAsync(token).ConfigureAwait(false);
            }
            catch (Exception e) when (!token.IsCancellationRequested)
            {
                failure = e;
            }
            catch (Exception)
            {
                continue;
            }

            try
            {
                await this.RecoverAsync(failure, token).ConfigureAwait(false);
            }
            catch (Exception) when (token.IsCancellationRequested)
            {
            }
        }
    }

    // Stryker disable Boolean : the upload runs on the thread pool, where there is no context to resume on
    private async Task<CancellationToken> WaitUntilRunningAsync()
    {
        while (true)
        {
            Task resumed;
            lock (this.gate)
            {
                if (this.cancelRequested)
                    throw new OperationCanceledException();

                if (this.state == ResumableUploadState.Running)
                {
                    this.attempt = new CancellationTokenSource();
                    return this.attempt.Token;
                }

                this.parked.TrySetResult(null);
                resumed = this.resumeSignal.Task;
            }

            // Stryker disable once Statement,Boolean : without the wait the loop spins until the upload resumes, which no test can tell apart
            await resumed.ConfigureAwait(false);
        }
    }

    // Stryker disable Boolean : the upload runs on the thread pool, where there is no context to resume on
    private async Task<ResumableUploadResult> AttemptAsync(CancellationToken token)
    {
        if (this.uploadUrl is null && await this.CreateAsync(token).ConfigureAwait(false) is { } created)
            return created;

        var head = this.freshUpload is not null && this.size > 0 ? null : await this.wire.HeadAsync(this.uploadUrl!, token).ConfigureAwait(false);
        this.freshUpload = null;
        if (head is not null)
            this.ReportOffset(head.Offset);

        if (head?.Offset == this.size)
            return await this.FinishFromHeadAsync(head.Response).ConfigureAwait(false);

        var patched = await this.wire.PatchAsync(this.uploadUrl!, this.plan.Source, this.plan.Options.ChunkSize, this.OnConfirmed, token).ConfigureAwait(false);
        if (patched.Failure is not null)
            ExceptionDispatchInfo.Capture(patched.Failure).Throw();

        return await this.FinishAfterPatchAsync(patched.Response, token).ConfigureAwait(false);
    }

    // Stryker disable Boolean : the upload runs on the thread pool, where there is no context to resume on
    private async Task<ResumableUploadResult?> CreateAsync(CancellationToken token)
    {
        var created = await this.wire.CreateAsync(this.size, this.plan.Metadata, token).ConfigureAwait(false);
        if (IsComplete(created.Response))
        {
            this.ReportOffset(this.size);
            return this.ResultOf(created.Response);
        }

        this.uploadUrl = created.Location;
        this.freshUpload = created.Location;
        await this.store.SaveAsync(this.NewRecord(created.Location), token).ConfigureAwait(false);
        return null;
    }

    private ResumableUploadRecord NewRecord(Uri location) => new()
    {
        UploadId = this.plan.UploadId,
        UploadUrl = location,
        BucketId = this.plan.BucketId,
        ObjectPath = this.plan.ObjectPath,
        Size = this.size,
        Upsert = this.plan.Upsert,
        Metadata = this.plan.Metadata,
        CreatedAt = this.timeProvider.GetUtcNow(),
    };

    // Stryker disable Boolean : the upload runs on the thread pool, where there is no context to resume on
    private async Task<ResumableUploadResult> FinishAfterPatchAsync(HttpResponseMessage? response, CancellationToken token)
    {
        if (response is not null && IsComplete(response))
            return await this.RemoveRecordThen(this.ResultOf(response)).ConfigureAwait(false);

        return await this.FinishFromHeadAsync((await this.wire.HeadAsync(this.uploadUrl!, token).ConfigureAwait(false)).Response).ConfigureAwait(false);
    }

    // Stryker disable Boolean : the upload runs on the thread pool, where there is no context to resume on
    private async Task<ResumableUploadResult> FinishFromHeadAsync(HttpResponseMessage head)
    {
        var result = this.ResultOf(head);
        if (result.ObjectId is null)
            throw NotCommitted();

        return await this.RemoveRecordThen(result).ConfigureAwait(false);
    }

    // Stryker disable Boolean : the upload runs on the thread pool, where there is no context to resume on
    private async Task<ResumableUploadResult> RemoveRecordThen(ResumableUploadResult result)
    {
        await this.store.RemoveAsync(this.plan.UploadId).ConfigureAwait(false);
        return result;
    }

    private ResumableUploadResult ResultOf(HttpResponseMessage response) => new()
    {
        Path = $"{this.plan.BucketId}/{this.plan.ObjectPath}",
        ObjectId = HeaderOf(response, "Supabase-Object-Id"),
        VersionId = HeaderOf(response, "Supabase-Object-Version-Id"),
    };

    private static bool IsComplete(HttpResponseMessage response) => response.Headers.Contains("Tus-Complete");

    private static string? HeaderOf(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Concat(values) : null;

    private static SupabaseStorageException NotCommitted()
    {
        var error = new SupabaseStorageException("The server received every byte but did not commit the object.");
        error.AddReason(FailureHint.Reason.UploadNotCommitted);
        return error;
    }

    private void OnConfirmed(long offset)
    {
        this.retries = 0;
        this.firstFailure = null;
        this.ReportOffset(offset);
    }

    private void ReportOffset(long offset)
    {
        if (offset == this.lastReported)
            return;

        this.lastReported = offset;
        this.reporter.Report(offset);
    }

    // Stryker disable Boolean : the upload runs on the thread pool, where there is no context to resume on
    private async Task RecoverAsync(Exception failed, CancellationToken token)
    {
        var failure = await ClassifiedFailure.ClassifyAsync(failed, this.signed).ConfigureAwait(false);
        if (this.uploadUrl is null || failure.Kind == FailureKind.Fatal)
            ExceptionDispatchInfo.Capture(failure.Error).Throw();

        if (failure.Kind == FailureKind.Gone)
            await this.RestartAsync().ConfigureAwait(false);
        else
            await this.WaitBeforeRetryAsync(failure.Error, token).ConfigureAwait(false);
    }

    // Stryker disable Boolean : the upload runs on the thread pool, where there is no context to resume on
    private async Task RestartAsync()
    {
        await this.store.RemoveAsync(this.plan.UploadId).ConfigureAwait(false);
        this.uploadUrl = null;
        this.retries = 0;
        this.firstFailure = null;
        this.ReportOffset(0);
    }

    // Stryker disable Boolean : the upload runs on the thread pool, where there is no context to resume on
    private async Task WaitBeforeRetryAsync(Exception error, CancellationToken token)
    {
        var delays = this.plan.Options.RetryDelays;
        this.firstFailure ??= this.timeProvider.GetTimestamp();
        if (this.retries >= delays.Count || this.timeProvider.GetElapsedTime(this.firstFailure.Value) >= this.plan.Options.RetryBudget)
            ExceptionDispatchInfo.Capture(error).Throw();

        await this.timeProvider.Delay(delays[this.retries++], token).ConfigureAwait(false);
    }

    private void Succeed(ResumableUploadResult result)
    {
        lock (this.gate)
            this.state = ResumableUploadState.Completed;

        this.completion.TrySetResult(result);
    }

    // Stryker disable Boolean : the upload runs on the thread pool, where there is no context to resume on
    private async Task FailAsync(Exception error)
    {
        if (error is OperationCanceledException && this.IsCancelling())
        {
            await this.TerminateAsync().ConfigureAwait(false);
            this.Settle(ResumableUploadState.Cancelled);
            this.completion.TrySetCanceled();
            return;
        }

        this.Settle(ResumableUploadState.Failed);
        this.completion.TrySetException(error.WithTraceId(this.wire.SentTraceId));
    }

    private bool IsCancelling()
    {
        lock (this.gate)
            return this.cancelRequested;
    }

    private void Settle(ResumableUploadState final)
    {
        lock (this.gate)
            this.state = final;
    }

    // Stryker disable Boolean : the upload runs on the thread pool, where there is no context to resume on
    private async Task TerminateAsync()
    {
        try
        {
            using var timeout = new CancellationTokenSource(TerminationTimeout);
            if (this.uploadUrl is not null)
                await this.wire.DeleteAsync(this.uploadUrl, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception)
        {
        }

        await this.RemoveRecordQuietlyAsync().ConfigureAwait(false);
    }

    // Stryker disable Boolean : the upload runs on the thread pool, where there is no context to resume on
    private async Task RemoveRecordQuietlyAsync()
    {
        try
        {
            await this.store.RemoveAsync(this.plan.UploadId).ConfigureAwait(false);
        }
        catch (Exception)
        {
        }
    }

    private void CleanUp()
    {
        // Stryker disable once Statement : releasing the registration changes nothing a caller can observe
        this.registration.Dispose();
        if (this.plan.OwnsSource)
            this.plan.Source.Dispose();
    }
}
