using System;
using System.Collections.Generic;
using NSubstitute;
using Supabase.Storage.FileBuckets.Common;

namespace Storage.Tests.Support;

/// <summary>
/// A progress reporter that keeps every report it receives, in order.
/// </summary>
public static class ProgressRecording
{
    public static IProgress<TransferProgress> Into(List<TransferProgress> reports)
    {
        var progress = Substitute.For<IProgress<TransferProgress>>();
        progress.When(p => p.Report(Arg.Any<TransferProgress>())).Do(call => reports.Add(call.ArgAt<TransferProgress>(0)));
        return progress;
    }
}
