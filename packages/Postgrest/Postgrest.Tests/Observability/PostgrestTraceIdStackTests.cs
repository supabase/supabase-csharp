using System.Diagnostics;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Support;
using Supabase.Core.Http;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;

namespace Postgrest.Tests.Observability;

/// <summary>
/// The exception of a failed Database request carries the trace id of the <c>traceparent</c> PostgREST received, read back by
/// the <c>fail_with_received_traceparent</c> function, which fails with the header in its message
/// (client.observability.trace_origination).
/// </summary>
[TestClass]
[TestCategory("E2E")]
[DoNotParallelize]
public class PostgrestTraceIdStackTests
{
    private const string FailingFunction = "fail_with_received_traceparent";

    [TestInitialize]
    public void ClearTheActiveTrace() => Activity.Current = null;

    [TestMethod]
    public async Task Rpc_ShouldThrowWithTheTraceIdTheServiceReceived_GivenNoActiveTrace()
    {
        var failure = await FailureOf(LocalStack.Client());
        failure.Message.Should().MatchRegex($"received traceparent: 00-{failure.TraceId}-[0-9a-f]{{16}}-00",
            "the SDK originates an unsampled trace and names it on the error, so the request can be found in the Supabase logs");
    }

    [TestMethod]
    public async Task Rpc_ShouldThrowWithoutATraceId_GivenOriginationIsOff()
    {
        var failure = await FailureOf(LocalStack.Client(new ClientOptions { TracePropagation = TracePropagation.ForwardOnly }));
        using (new AssertionScope())
        {
            failure.Message.Should().Contain("received traceparent: none", "with origination off, a request without an active trace carries no traceparent");
            failure.TraceId.Should().BeNull("a request sent without a traceparent has no trace id to report");
        }
    }

    private static async Task<PostgrestException> FailureOf(Client client)
    {
        var call = () => client.Rpc(FailingFunction, null);
        return (await call.Should().ThrowAsync<PostgrestException>()).Which;
    }
}
