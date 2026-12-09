using System;
using System.Threading;

namespace Supabase.Storage.FileBuckets.ResumableUpload;

/// <summary>
///     Completes tasks so that their <c>ConfigureAwait(false)</c> continuations run inline, on the completing thread.
/// </summary>
/// <remarks>
///     .NET only runs those continuations inline when no synchronization context (or the base one) is current; under
///     any other (Unity's, a UI framework's) it queues them to the thread pool, which single-threaded hosts (Unity
///     WebGL) do not have. Completing with no context current keeps the upload moving on such hosts.
/// </remarks>
internal static class InlineCompletion
{
    /// <summary>Runs <paramref name="complete" /> with no synchronization context current.</summary>
    public static void Run(Action complete)
    {
        var previous = SynchronizationContext.Current;
        if (previous == null)
        {
            complete();
            return;
        }

        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            complete();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }
}