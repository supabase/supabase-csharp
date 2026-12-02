using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.Core;

namespace Supabase.TestSupport;

/// <summary>
/// An <see cref="ILogger"/> substitute that keeps every record written to it as its level, event name and rendered message.
/// Safe to read while the code under test still writes to it, from any thread.
/// </summary>
public sealed class LogCapture
{
    /// <summary>One record written to the logger.</summary>
    /// <param name="Level">The level it was written at.</param>
    /// <param name="EventName">The name of its event, or empty when the event has none.</param>
    /// <param name="Message">The message as the logger's formatter renders it.</param>
    public sealed record Record(LogLevel Level, string EventName, string Message);

    private readonly List<Record> records = new();

    /// <summary>Creates a capture whose logger accepts records at <paramref name="minimumLevel"/> and above.</summary>
    /// <param name="minimumLevel">The lowest level the logger reports as enabled.</param>
    public LogCapture(LogLevel minimumLevel = LogLevel.Debug)
    {
        this.Logger = Substitute.For<ILogger>();
        this.Logger.IsEnabled(Arg.Any<LogLevel>()).Returns(call => call.Arg<LogLevel>() >= minimumLevel);
        this.Logger.When(logger => logger.Log(Arg.Any<LogLevel>(), Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(),
                Arg.Any<Func<Arg.AnyType, Exception?, string>>()))
            .Do(call => this.Add(Render(call)));
    }

    /// <summary>The logger to hand to the code under test.</summary>
    public ILogger Logger { get; }

    /// <summary>The records written so far, as a snapshot that later writes leave unchanged.</summary>
    public IReadOnlyList<Record> Records
    {
        get
        {
            lock (this.records)
                return this.records.ToArray();
        }
    }

    /// <summary>A logger that is enabled at every level and throws on every write.</summary>
    public static ILogger Throwing()
    {
        var logger = Substitute.For<ILogger>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        logger.When(substitute => substitute.Log(Arg.Any<LogLevel>(), Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(),
                Arg.Any<Func<Arg.AnyType, Exception?, string>>()))
            .Do(_ => throw new InvalidOperationException("the logger is broken"));
        return logger;
    }

    private static Record Render(CallInfo call)
    {
        var arguments = call.Args();
        var formatter = (Delegate) arguments[4]!;
        return new Record(call.Arg<LogLevel>(), call.Arg<EventId>().Name ?? string.Empty, (string) formatter.DynamicInvoke(arguments[2], arguments[3])!);
    }

    private void Add(Record record)
    {
        lock (this.records)
            this.records.Add(record);
    }
}
