using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Core.Http;
using Supabase.Gotrue;
using Supabase.Gotrue.Exceptions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Gotrue.Tests.Observability;

/// <summary>
/// The <see cref="GotrueException"/> of a failed Auth request carries the trace id of the <c>traceparent</c> it was sent with,
/// also when no response arrived (client.observability.trace_origination, "Trace id on errors").
/// </summary>
[TestClass]
[TestCategory("Contract")]
[DoNotParallelize]
public class GotrueTraceIdTests
{
    private WireMockServer server = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        Activity.Current = null;
        this.server = WireMockServer.Start();
    }

    [TestCleanup]
    public void TestCleanup() => this.server.Stop();

    [TestMethod]
    public async Task Settings_ShouldThrowWithTheSentTraceId_GivenTheServiceRejectsTheRequest()
    {
        this.RespondWith(Response.Create().WithStatusCode(400).WithBody("{\"error_code\":\"validation_failed\"}"));
        (await FailureOf(this.Client())).TraceId.Should().Be(this.SentTraceId(), "the error names the trace of the request that failed");
    }

    [TestMethod]
    public async Task Settings_ShouldThrowWithTheSentTraceId_GivenTheBodyCannotBeRead()
    {
        this.RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "text/html").WithBody("<html>proxy</html>"));
        (await FailureOf(this.Client())).TraceId.Should().Be(this.SentTraceId(), "a reply the SDK cannot read fails the request too");
    }

    [TestMethod]
    public async Task Settings_ShouldThrowWithATraceId_GivenNoResponseArrived()
    {
        var url = this.server.Url!;
        this.server.Stop();
        (await FailureOf(new Client(new ClientOptions { Url = url }))).TraceId.Should().MatchRegex("^[0-9a-f]{32}$",
            "the error of a request that got no response still names its trace");
    }

    [TestMethod]
    public async Task Settings_ShouldThrowWithoutATraceId_GivenTheRequestCarriedNoTraceParent()
    {
        this.RespondWith(Response.Create().WithStatusCode(400).WithBody("{\"error_code\":\"validation_failed\"}"));
        (await FailureOf(this.Client(TracePropagation.ForwardOnly))).TraceId.Should().BeNull(
            "a request sent without a traceparent has no trace id to report");
    }

    private Client Client(TracePropagation propagation = TracePropagation.Enabled) =>
        new(new ClientOptions { Url = this.server.Url!, TracePropagation = propagation });

    private void RespondWith(IResponseBuilder response) => this.server.Given(Request.Create().UsingAnyMethod()).RespondWith(response);

    private string SentTraceId() => this.server.LogEntries.Single().RequestMessage!.Headers!["traceparent"].Single().Split('-')[1];

    private static async Task<GotrueException> FailureOf(Client client)
    {
        var call = () => client.Settings();
        return (await call.Should().ThrowAsync<GotrueException>()).Which;
    }
}
