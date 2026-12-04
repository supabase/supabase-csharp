using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Supabase.Gotrue;

/// <summary>
///     An async mutex that hands over to the next waiter inline, on the releasing thread.
/// </summary>
/// <remarks>
///     <c>SemaphoreSlim</c> resumes a waiter on the thread pool, which single-threaded hosts (Unity WebGL) do
///     not have, so a contended wait never returns there. This gate completes the waiter's task from
///     <see cref="Release" /> (or from cancellation) with no synchronization context current, so its
///     <c>ConfigureAwait(false)</c> continuation runs inline instead of being queued. Waiters are served in order.
/// </remarks>
internal sealed class SerialGate
{
    private readonly object sync = new();
    private readonly Queue<TaskCompletionSource<bool>> waiters = new();
    private bool held;

    /// <summary>Waits until the gate is free and takes it. Completes synchronously when it is free already.</summary>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was cancelled before the gate was taken.</exception>
    public Task WaitAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        TaskCompletionSource<bool> waiter;
        lock (this.sync)
        {
            if (!this.held)
            {
                this.held = true;
                return Task.CompletedTask;
            }

            // No RunContinuationsAsynchronously: that would queue the continuation to the thread pool.
            waiter = new TaskCompletionSource<bool>();
            this.waiters.Enqueue(waiter);
        }

        return cancellationToken.CanBeCanceled ? WaitCancellable(waiter, cancellationToken) : waiter.Task;
    }

    /// <summary>Releases the gate, handing it to the next waiter (whose continuation runs before this returns).</summary>
    /// <exception cref="InvalidOperationException">The gate is not held.</exception>
    public void Release()
    {
        while (true)
        {
            TaskCompletionSource<bool> next;
            lock (this.sync)
            {
                if (!this.held)
                {
                    throw new InvalidOperationException("The gate is not held.");
                }

                if (this.waiters.Count == 0)
                {
                    this.held = false;
                    return;
                }

                next = this.waiters.Dequeue();
            }

            // A waiter cancelled meanwhile refuses the hand-over; offer the gate to the one after it.
            if (CompleteInline(() => next.TrySetResult(true)))
            {
                return;
            }
        }
    }

    private static async Task WaitCancellable(TaskCompletionSource<bool> waiter, CancellationToken cancellationToken)
    {
        using (cancellationToken.Register(() => CompleteInline(() => waiter.TrySetCanceled(cancellationToken))))
        {
            await waiter.Task.ConfigureAwait(false);
        }
    }

    /// <summary>
    ///     Runs <paramref name="complete" /> with no synchronization context current. .NET only runs a completed
    ///     task's <c>ConfigureAwait(false)</c> continuations inline when none (or the base one) is current; under any
    ///     other (Unity's, a UI framework's) it queues them to the thread pool instead.
    /// </summary>
    private static bool CompleteInline(Func<bool> complete)
    {
        var previous = SynchronizationContext.Current;
        if (previous == null)
        {
            return complete();
        }

        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            return complete();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }
}
