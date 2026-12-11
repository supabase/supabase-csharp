using Microsoft.Extensions.Logging;
using NSubstitute;
using Supabase.TestSupport;

namespace AspNetCore.Authentication.Tests.Support;

/// <summary>
/// Routes the package's log category to a <see cref="LogCapture"/>.
/// </summary>
internal static class LogCaptureProvider
{
    internal const string Category = "Supabase.AspNetCore.Authentication";

    internal static ILoggerProvider For(ILogger logger)
    {
        var provider = Substitute.For<ILoggerProvider>();
        provider.CreateLogger(Category).Returns(logger);
        return provider;
    }
}
