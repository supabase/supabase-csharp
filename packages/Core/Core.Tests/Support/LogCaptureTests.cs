using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.TestSupport;

namespace Core.Tests.Support;

/// <summary>
/// <see cref="LogCapture"/> is read by a test while the code under test still writes to it, often from another thread:
/// the records a test reads are a snapshot that later writes never change, and no write is lost.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class LogCaptureTests
{
    private const int Writes = 10_000;

    [TestMethod]
    public void Records_ShouldStayUnchanged_GivenAWriteWhileTheyAreRead()
    {
        var capture = new LogCapture();
        capture.Logger.LogInformation("first");
        var read = () =>
        {
            foreach (var _ in capture.Records)
                capture.Logger.LogInformation("written while the records are read");
        };
        read.Should().NotThrow("a test polls the records while a background timer or request still logs");
    }

    [TestMethod]
    public void Records_ShouldKeepEveryWrite_GivenWritesFromSeveralThreads()
    {
        var capture = new LogCapture();
        Parallel.For(0, Writes, index => capture.Logger.LogInformation("write {Index}", index));
        capture.Records.Select(record => record.Message).Should().HaveCount(Writes, "concurrent writes must not overwrite one another");
    }
}
