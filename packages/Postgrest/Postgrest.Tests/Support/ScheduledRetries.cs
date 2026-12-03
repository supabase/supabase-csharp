using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Extensions.Time.Testing;
using Supabase.TestSupport;

namespace Postgrest.Tests.Support;

/// <summary>
///     Reads the retries a client scheduled from its <see cref="LogCapture" /> and lets them run on a
///     <see cref="FakeTimeProvider" />, so a test waits for no backoff in real time. A retry is logged once its wait is
///     on the clock, so advancing the clock after the record appears always releases it.
/// </summary>
internal sealed partial class ScheduledRetries(FakeTimeProvider clock, LogCapture logs)
{
    private const string RetryEvent = "RetryScheduled";

    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    internal IReadOnlyList<TimeSpan> Delays =>
        logs.Records.Where(record => record.EventName == RetryEvent).Select(record => DelayOf(record.Message)).ToList();

    internal async Task RunUntilCompleted(Task request)
    {
        var released = 0;
        var watch = Stopwatch.StartNew();
        while (!request.IsCompleted && watch.Elapsed < Patience)
        {
            if (this.Delays.Count > released)
            {
                released++;
                clock.Advance(LongestWait);
                continue;
            }

            await Task.WhenAny(request, Task.Delay(TimeSpan.FromMilliseconds(5)));
        }

        await request.WaitAsync(Patience);
    }

    internal async Task UntilScheduled(int retries)
    {
        var watch = Stopwatch.StartNew();
        while (this.Delays.Count < retries && watch.Elapsed < Patience)
            await Task.Delay(TimeSpan.FromMilliseconds(5));
    }

    private static TimeSpan DelayOf(string message) =>
        TimeSpan.FromMilliseconds(double.Parse(DelayPattern().Match(message).Groups["ms"].Value, CultureInfo.InvariantCulture));

    [GeneratedRegex(@" in (?<ms>[0-9.E+-]+) ms$")]
    private static partial Regex DelayPattern();
}
