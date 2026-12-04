using System;
using System.Threading;
using System.Threading.Tasks;

namespace Supabase.TestSupport;

/// <summary>
///     Plays a caller that blocks on the task from a synchronization context that never runs posted continuations,
///     like a UI thread calling <c>.Wait()</c>: an SDK call that resumes on the caller's context never completes.
/// </summary>
public static class BlockingCaller
{
    private static readonly TimeSpan DeadlockTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Runs <paramref name="call"/> under that context and reports whether it completes within the deadlock timeout.</summary>
    public static bool Completes(Func<Task> call)
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new IdleContext());
        try
        {
            return call().Wait(DeadlockTimeout);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    private sealed class IdleContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) { }
    }
}
