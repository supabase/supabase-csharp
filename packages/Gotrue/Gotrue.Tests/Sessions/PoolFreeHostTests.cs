#region

using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using static Supabase.Gotrue.Constants;

#endregion

namespace Gotrue.Tests.Sessions;

/// <summary>
///     A single-threaded host (Unity WebGL) has no thread pool, and its synchronization context only runs work it
///     queued itself. An await that captures that context, or a hand-off through the pool, leaves the call
///     pending for good there. These tests stand in for that host: a context that keeps what it is given and
///     never runs it, and an HTTP handler whose response the test delivers later, from outside the SDK, the way
///     the host finishes a request. Every await in the SDK is then pending when the response arrives, so one
///     that captured the context would queue its continuation and the call would never finish.
/// </summary>
[TestClass]
[TestCategory("Contract")]
[DoNotParallelize]
public class PoolFreeHostTests
{
    private const string SessionJson =
        """{"access_token":"access","token_type":"bearer","expires_in":3600,"refresh_token":"refresh","user":{"id":"7f1d6a52-3c1c-4c8e-8a53-0d5e9b6f6a10","email":"user@supabase.io"}}""";

    private DeferredHandler handler = null!;
    private HeldWorkContext host = null!;
    private SynchronizationContext? previous;

    [TestInitialize]
    public void TestInitialize()
    {
        this.previous = SynchronizationContext.Current;
        this.host = new HeldWorkContext();
        this.handler = new DeferredHandler();
        SynchronizationContext.SetSynchronizationContext(this.host);
    }

    [TestCleanup]
    public void TestCleanup() => SynchronizationContext.SetSynchronizationContext(this.previous);

    [TestMethod]
    public void SignInWithPassword_ShouldFinishWhenTheResponseArrives_GivenAHostThatNeverRunsQueuedWork()
    {
        var client = this.NewClient();

        var signIn = client.SignInWithPassword("user@supabase.io", "a-password");
        signIn.IsCompleted.Should().BeFalse("the response has not arrived yet");
        this.handler.DeliverNext();

        this.AssertFinished(signIn);
        signIn.Result!.AccessToken.Should().Be("access");
    }

    [TestMethod]
    public void SignUp_ShouldFinishWhenTheResponseArrives_GivenAHostThatNeverRunsQueuedWork()
    {
        var client = this.NewClient();

        var signUp = client.SignUpAsync(SignUpType.Email, "user@supabase.io", "a-password");
        signUp.IsCompleted.Should().BeFalse("the response has not arrived yet");
        this.handler.DeliverNext();

        this.AssertFinished(signUp);
    }

    [TestMethod]
    public void RefreshToken_ShouldFinishWhenTheResponseArrives_GivenAHostThatNeverRunsQueuedWork()
    {
        var client = this.NewClient();
        var signIn = client.SignInWithPassword("user@supabase.io", "a-password");
        this.handler.DeliverNext();
        this.AssertFinished(signIn);

        var refresh = client.RefreshToken();
        refresh.IsCompleted.Should().BeFalse("the refresh response has not arrived yet");
        this.handler.DeliverNext();

        this.AssertFinished(refresh);
    }

    private void AssertFinished(Task task)
    {
        task.IsCompletedSuccessfully.Should().BeTrue("the call must finish without the host running anything");
        this.host.Queued.Should().Be(0, "the SDK must not capture the caller's synchronization context");
    }

    private Client NewClient() =>
        new(new ClientOptions
        {
            Url = "http://auth.test",
            AutoRefreshToken = false,
            AllowUnconfirmedUserSessions = true,
            HttpClient = new HttpClient(this.handler),
            Headers = new Dictionary<string, string> { { "apikey", "test-api-key" } },
        });

    /// <summary>A single-threaded host's context: it keeps what it is handed and never runs it.</summary>
    private sealed class HeldWorkContext : SynchronizationContext
    {
        private int queued;

        public int Queued => this.queued;

        public override void Post(SendOrPostCallback d, object? state) => Interlocked.Increment(ref this.queued);

        public override void Send(SendOrPostCallback d, object? state) => Interlocked.Increment(ref this.queued);
    }

    /// <summary>Holds each request until the test delivers its response, as a host that finishes requests on its own.</summary>
    private sealed class DeferredHandler : HttpMessageHandler
    {
        private readonly Queue<TaskCompletionSource<HttpResponseMessage>> pending = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new TaskCompletionSource<HttpResponseMessage>();
            this.pending.Enqueue(response);
            return response.Task;
        }

        /// <summary>Delivers the oldest held response from the host's own thread, with no context current.</summary>
        public void DeliverNext()
        {
            var host = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                this.pending.Dequeue().SetResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(SessionJson, Encoding.UTF8, "application/json")
                });
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(host);
            }
        }
    }
}
