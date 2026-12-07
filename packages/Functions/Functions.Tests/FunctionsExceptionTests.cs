using System;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Functions.Exceptions;

namespace Functions.Tests;

/// <summary>
/// Covers <see cref="FunctionsException"/> built by a caller: it keeps the failure it wraps, and has no trace id since no request
/// was sent for it.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class FunctionsExceptionTests
{
    [TestMethod]
    public void FunctionsException_ShouldKeepTheWrappedFailureWithoutATraceId_GivenACallerWrapsAFailure()
    {
        var wrapped = new InvalidOperationException("inner");
        new FunctionsException("outer", wrapped).Should().BeEquivalentTo(new { Message = "outer", InnerException = wrapped, TraceId = (string?) null },
            options => options.ExcludingMissingMembers());
    }
}
