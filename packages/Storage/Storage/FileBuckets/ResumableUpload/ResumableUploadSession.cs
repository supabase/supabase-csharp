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
    private readonly TaskCompletionSource<ResumableUploadResult> completion = new();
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
        CancellationTokenSource running;
        lock (this.gate)
        {
            if (this.state != ResumableUploadState.Running)
                return;

            this.state = ResumableUploadState.Paused;
            running = this.attempt;
            parkedOrDone = Task.WhenAny(this.parked.Task, this.completion.Task);
        }

        InlineCompletion.Run(running.Cancel);
        await parkedOrDone.ConfigureAwait(false);
    }

    public void Resume()
    {
        TaskCompletionSource<object?> wasParked;
        TaskCompletionSource<object?> wasWaiting;
        lock (this.gate)
        {
            if (this.state != ResumableUploadState.Paused)
                return;

            this.state = ResumableUploadState.Running;
            wasParked = this.parked;
            wasWaiting = this.resumeSignal;
            this.resumeSignal = NewSignal();
            this.parked = NewSignal();
        }

        InlineCompletion.Run(() =>
        {
            wasParked.TrySetResult(null);
            wasWaiting.TrySetResult(null);
        });
    }

    public async Task CancelAsync()
    {
        CancellationTokenSource running;
        TaskCompletionSource<object?> waiting;
        lock (this.gate)
        {
            this.cancelRequested = true;
            running = this.attempt;
            waiting = this.resumeSignal;
        }

        InlineCompletion.Run(() =>
        {
            running.Cancel();
            waiting.TrySetResult(null);
        });
        await Task.WhenAny(this.completion.Task).ConfigureAwait(false);
    }

    private static TaskCompletionSource<object?> NewSignal() => new();

    internal ResumableUploadSession StartOnTheCallersThread()
    {
        _ = this.RunAsync();
        return this;
    }

    // Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
    private async Task RunAsync()
    {
        var settle = await this.TransferAsync().ConfigureAwait(false);
        InlineCompletion.Run(settle);
    }

    private async Task<Action> TransferAsync()
    {
        using var activity = StorageInstrumentation.StartHttpActivity(HttpMethod.Post, this.endpoint, StorageInstrumentation.DirectionUpload);
        var startTimestamp = Stopwatch.GetTimestamp();
        string? errorType = null;
        try
        {
            var result = await this.DriveAsync().ConfigureAwait(false);
            this.CleanUp();
            return this.Succeed(result);
        }
        catch (Exception e)
        {
            errorType = e.GetType().FullName;
            activity.SetFailure(e);
            this.CleanUp();
            return await this.FailAsync(e).ConfigureAwait(false);
        }
        finally
        {
            StorageInstrumentation.RecordTransfer(StorageInstrumentation.DirectionUpload, HttpMethod.Post, this.endpoint, this.size, null, errorType, startTimestamp);
        }
    }

    // Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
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

    // Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
    private async Task<CancellationToken> WaitUntilRunningAsync()
    {
        while (true)
        {
            Task resumed;
            TaskCompletionSource<object?> nowParked;
            lock (this.gate)
            {
                if (this.cancelRequested)
                    throw new OperationCanceledException();

                if (this.state == ResumableUploadState.Running)
                {
                    this.attempt = new CancellationTokenSource();
                    return this.attempt.Token;
                }

                nowParked = this.parked;
                resumed = this.resumeSignal.Task;
            }

            InlineCompletion.Run(() => nowParked.TrySetResult(null));

            // Stryker disable once Statement,Boolean : without the wait the loop spins until the upload resumes, which no test can tell apart
            await resumed.ConfigureAwait(false);
        }
    }

    // Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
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

    // Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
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

    // Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
    private async Task<ResumableUploadResult> FinishAfterPatchAsync(HttpResponseMessage? response, CancellationToken token)
    {
        if (response is not null && IsComplete(response))
            return await this.RemoveRecordThen(this.ResultOf(response)).ConfigureAwait(false);

        return await this.FinishFromHeadAsync((await this.wire.HeadAsync(this.uploadUrl!, token).ConfigureAwait(false)).Response).ConfigureAwait(false);
    }

    // Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
    private async Task<ResumableUploadResult> FinishFromHeadAsync(HttpResponseMessage head)
    {
        var result = this.ResultOf(head);
        if (result.ObjectId is null)
            throw NotCommitted();

        return await this.RemoveRecordThen(result).ConfigureAwait(false);
    }

    // Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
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

    // Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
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

    // Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
    private async Task RestartAsync()
    {
        await this.store.RemoveAsync(this.plan.UploadId).ConfigureAwait(false);
        this.uploadUrl = null;
        this.retries = 0;
        this.firstFailure = null;
        this.ReportOffset(0);
    }

    // Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
    private async Task WaitBeforeRetryAsync(Exception error, CancellationToken token)
    {
        var delays = this.plan.Options.RetryDelays;
        this.firstFailure ??= this.timeProvider.GetTimestamp();
        if (this.retries >= delays.Count || this.timeProvider.GetElapsedTime(this.firstFailure.Value) >= this.plan.Options.RetryBudget)
            ExceptionDispatchInfo.Capture(error).Throw();

        await this.timeProvider.Delay(delays[this.retries++], token).ConfigureAwait(false);
    }

    private Action Succeed(ResumableUploadResult result)
    {
        this.Settle(ResumableUploadState.Completed);
        return () => this.completion.TrySetResult(result);
    }

    // Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
    private async Task<Action> FailAsync(Exception error)
    {
        if (error is OperationCanceledException && this.IsCancelling())
        {
            await this.TerminateAsync().ConfigureAwait(false);
            this.Settle(ResumableUploadState.Cancelled);
            return () => this.completion.TrySetCanceled();
        }

        this.Settle(ResumableUploadState.Failed);
        var failure = error.WithTraceId(this.wire.SentTraceId);
        return () => this.completion.TrySetException(failure);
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

    // Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
    private async Task TerminateAsync()
    {
        try
        {
            using var timeout = this.timeProvider.CreateCancellationTokenSource(TerminationTimeout);
            if (this.uploadUrl is not null)
                await this.wire.DeleteAsync(this.uploadUrl, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception)
        {
        }

        await this.RemoveRecordQuietlyAsync().ConfigureAwait(false);
    }

    // Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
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
