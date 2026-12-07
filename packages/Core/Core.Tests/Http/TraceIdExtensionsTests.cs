using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Core.Http;

namespace Core.Tests.Http;

/// <summary>
/// An exception thrown for a failed request carries the trace id of the <c>traceparent</c> the request was sent with, also when
/// no response arrived, so an application without a tracer can find the request in the Supabase logs
/// (client.observability.trace_origination, "Trace id on errors").
/// </summary>
[TestClass]
[TestCategory("Unit")]
[DoNotParallelize]
public class TraceIdExtensionsTests
{
    private const string CallerTraceParent = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01";
    private const string CallerTraceId = "0af7651916cd43dd8448eb211c80319c";

    [TestInitialize]
    public void ClearTheActiveTrace() => Activity.Current = null;

    [TestMethod]
    public async Task GetTraceId_ShouldBeTheSentTraceId_GivenNoResponseArrived()
    {
        var handler = new RecordingHandler(_ => throw new HttpRequestException("connection refused"));
        var failure = await FailureOf(handler, TracePropagation.Enabled, new RetryOptions());
        failure.GetTraceId().Should().Be(TraceIdOf(handler.Sent.Single()), "the error of a request that got no response still names its trace");
    }

    [TestMethod]
    public async Task GetTraceId_ShouldBeTheSharedTraceId_GivenEveryAttemptFailed()
    {
        var handler = new RecordingHandler(_ => throw new HttpRequestException("connection refused"));
        var failure = await FailureOf(handler, TracePropagation.Enabled, new RetryOptions { MaxRetries = 1, BaseDelay = TimeSpan.Zero, MaxDelay = TimeSpan.Zero });
        failure.GetTraceId().Should().Be(TraceIdOf(handler.Sent.Last()), "a retried request reports the trace id its attempts share");
    }

    [TestMethod]
    public async Task GetTraceId_ShouldBeTheSentTraceId_GivenTheSendWasCancelled()
    {
        var handler = new RecordingHandler(_ => throw new OperationCanceledException());
        var failure = await FailureOf(handler, TracePropagation.Enabled, new RetryOptions());
        failure.GetTraceId().Should().Be(TraceIdOf(handler.Sent.Single()), "a request that never got a response, for any reason, names its trace");
    }

    [TestMethod]
    public async Task GetTraceId_ShouldBeNull_GivenTheRequestCarriedNoTraceParent()
    {
        var handler = new RecordingHandler(_ => throw new HttpRequestException("connection refused"));
        (await FailureOf(handler, TracePropagation.Disabled, new RetryOptions())).GetTraceId().Should().BeNull(
            "the trace id is absent when the request carried no traceparent");
    }

    [TestMethod]
    public async Task GetTraceId_ShouldBeTheCallersTraceId_GivenTheCallerSetTheTraceParent()
    {
        var handler = new RecordingHandler(_ => throw new HttpRequestException("connection refused"));
        (await FailureOf(handler, TracePropagation.Disabled, new RetryOptions(), CallerTraceParent)).GetTraceId().Should().Be(CallerTraceId,
            "the trace id is the one of the traceparent the request was sent with, whoever set it");
    }

    [TestMethod]
    [DataRow("not-a-traceparent")]
    [DataRow("00-0AF7651916CD43DD8448EB211C80319C-b7ad6b7169203331-01")]
    [DataRow("00-0af7651916cd43dd8448eb211c8031-b7ad6b7169203331-01")]
    [DataRow("00-0af7651916cd43dd8448eb211c80319c-b7ad6b71692033-01")]
    [DataRow("x00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01")]
    [DataRow("00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331")]
    public async Task GetTraceId_ShouldBeNull_GivenTheTraceParentIsNotW3C(string traceParent)
    {
        var handler = new RecordingHandler(_ => throw new HttpRequestException("connection refused"));
        (await FailureOf(handler, TracePropagation.Disabled, new RetryOptions(), traceParent)).GetTraceId().Should().BeNull(
            "only a traceparent in the W3C format has a trace id to report");
    }

    [TestMethod]
    public void GetTraceId_ShouldBeNull_GivenTheExceptionWasNotThrownForARequest() =>
        new InvalidOperationException().GetTraceId().Should().BeNull("only the error of a request has a trace id");

    [TestMethod]
    public async Task SendAsync_ShouldAnswerWithTheRequestItSent_GivenTheHandlerLeftItOut()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        using var client = new HttpClient(handler);
        using var response = await RetryExecutor.SendAsync(client, Get, new RetryOptions());
        response.RequestMessage.Should().BeSameAs(handler.Sent.Single(), "the response names the request it answers, so its error can carry the trace id");
    }

    [TestMethod]
    public async Task SendAsync_ShouldKeepTheRequestTheHandlerAnswered_GivenTheHandlerSetIt()
    {
        using var answered = Get();
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError) { RequestMessage = answered });
        using var client = new HttpClient(handler);
        using var response = await RetryExecutor.SendAsync(client, Get, new RetryOptions());
        response.RequestMessage.Should().BeSameAs(answered, "the SDK fills in the request only when the handler left it out");
    }

    private static async Task<Exception> FailureOf(RecordingHandler handler, TracePropagation propagation, RetryOptions retry, string? traceParent = null)
    {
        using var client = new HttpClient(handler);
        var send = () => RetryExecutor.SendAsync(client, () => RequestWith(traceParent), retry, propagation, null, TimeProvider.System, CancellationToken.None);
        return (await send.Should().ThrowAsync<Exception>()).Which;
    }

    private static HttpRequestMessage Get() => new(HttpMethod.Get, "http://localhost/");

    private static HttpRequestMessage RequestWith(string? traceParent)
    {
        var request = Get();
        if (traceParent is not null)
            request.Headers.TryAddWithoutValidation("traceparent", traceParent);
        return request;
    }

    private static string TraceIdOf(HttpRequestMessage request) => request.Headers.GetValues("traceparent").Single().Split('-')[1];

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Sent { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.Sent.Add(request);
            return Task.FromResult(respond(request));
        }
    }
}
