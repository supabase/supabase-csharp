using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;
using Supabase.Tests.Models;

namespace Supabase.Tests;

/// <summary>
/// Runs the SDK the way a Unity WebGL player does, so a change that sends work to the thread pool fails here
/// rather than as a silent freeze in someone's game. A WebGL player has one thread and no pool:
/// <list type="bullet">
/// <item>calls start on the main thread, with Unity's <see cref="SynchronizationContext"/> current;</item>
/// <item>responses arrive on that thread from the frame loop, with the context cleared while the request's task
/// completes (UnityWebRequestHandler and InlineContinuations in the Unity package do exactly this);</item>
/// <item>anything the SDK queues to the thread pool never runs.</item>
/// </list>
/// The pool can't be removed from a test process, so instead every request the SDK sends and every call's
/// completion must happen on the host thread. A continuation that hopped to the pool shows up as SDK code running
/// on another thread. That is how SignInWithPassword froze on WebGL while SignUp worked: one await in Gotrue
/// without ConfigureAwait(false) captured Unity's context, and the next continuation went to the pool.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class SingleThreadedHostTests
{
    [TestMethod]
    public void Client_ShouldCompleteEveryCallOnTheHostThread_GivenNoThreadPool()
    {
        SingleThreadedHost.Run(async (host, browser) =>
        {
            var options = new SupabaseOptions
            {
                AutoConnectRealtime = false,
                SessionHandler = new MemoryPersistence(),
                TimeProvider = new FakeTimeProvider(DateTimeOffset.UtcNow),
                HttpClient = browser.Client,
            };
            options.StorageClientOptions.HttpRequestClient = browser.Client;
            options.StorageClientOptions.HttpUploadClient = browser.Client;
            options.StorageClientOptions.HttpDownloadClient = browser.Client;
            var client = new Client("https://project.example.test", "sb_publishable_test", options);
            var statesRecordedByTheListener = new List<(Constants.AuthState State, Thread Thread)>();
            client.Auth.AddStateChangedListener((_, state) => statesRecordedByTheListener.Add((state, Thread.CurrentThread)));

            await host.Step("InitializeAsync", () => client.InitializeAsync());
            await host.Step("SignUp (email confirmation on, so no session)", () => client.Auth.SignUpAsync(Constants.SignUpType.Email, "player@example.com", "password"));
            await host.Step("SignInWithPassword", () => client.Auth.SignInWithPassword("player@example.com", "password"));
            await host.Step("RefreshSession", () => client.Auth.RefreshSession());
            await host.Step("Postgrest Get", () => client.From<Channel>().Select("id,slug").Limit(10).Get());
            await host.Step("Storage Upload", () => client.Storage.From("avatars").Upload(new byte[] { 1, 2, 3 }, "a.bin"));
            await host.Step("Storage Download", () => client.Storage.From("avatars").Download("a.bin", (EventHandler<float>?) null));
            await host.Step("Functions Invoke", () => client.Functions.Invoke("hello"));
            await host.Step("SignOut", () => client.Auth.SignOut());

            statesRecordedByTheListener.Select(s => s.State).Should().Contain(Constants.AuthState.SignedIn).And.Contain(Constants.AuthState.SignedOut);
            foreach (var (state, thread) in statesRecordedByTheListener)
            {
                thread.Should().BeSameAs(Thread.CurrentThread, $"the {state} listener should run on the host thread");
            }
        });
    }

    /// <summary>One thread with a Unity-like context, pumped once per frame, and a fake browser delivering responses.</summary>
    private sealed class SingleThreadedHost
    {
        private const int MaxFramesPerStep = 200;
        private readonly FrameContext context = new();
        private readonly FakeBrowser browser;
        private readonly Thread thread;

        private SingleThreadedHost()
        {
            this.thread = Thread.CurrentThread;
            this.browser = new FakeBrowser(this);
        }

        public static void Run(Func<SingleThreadedHost, FakeBrowser, Task> body)
        {
            ExceptionDispatchInfo? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    new SingleThreadedHost().RunOnThisThread(body);
                }
                catch (Exception e)
                {
                    failure = ExceptionDispatchInfo.Capture(e);
                }
            })
            { Name = "host main thread" };
            thread.Start();
            thread.Join();
            failure?.Throw();
        }

        private void RunOnThisThread(Func<SingleThreadedHost, FakeBrowser, Task> body)
        {
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(this.context);
            try
            {
                Task? run = null;
                this.context.Post(_ => run = body(this, this.browser), null);
                var frameBudgetForAllSteps = MaxFramesPerStep * 20;
                for (var frame = 0; frame < frameBudgetForAllSteps && run is not { IsCompleted: true }; frame++)
                {
                    this.Frame();
                }

                run.Should().NotBeNull();
                run!.IsCompleted.Should().BeTrue("the run should finish within the frame budget");
                run.GetAwaiter().GetResult();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }

        private static void IdleUntilNextFrame() => Thread.Sleep(1);

        private static void WaitForTheContinuationToRecordItsThread(Func<bool> recorded) => SpinWait.SpinUntil(recorded, 1000);

        private void Frame()
        {
            this.context.Pump();
            this.browser.Deliver();
            if (this.browser.HasInFlight)
            {
                return;
            }

            IdleUntilNextFrame();
        }

        /// <summary>
        /// Starts <paramref name="call"/> from the host thread (with Unity's context current, as game code would) and
        /// waits, a frame at a time, for it to finish there.
        /// </summary>
        public async Task Step(string name, Func<Task> call)
        {
            Thread? completedOn = null;
            var task = call();
            _ = task.ContinueWith(_ => completedOn = Thread.CurrentThread, CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

            for (var frame = 0; frame < MaxFramesPerStep && !task.IsCompleted; frame++)
            {
                await new NextFrame(this.context);
            }

            task.IsCompleted.Should().BeTrue($"{name} should complete within {MaxFramesPerStep} frames (it never will on WebGL if its work went to the thread pool)");
            if (task.IsFaulted)
            {
                Assert.Fail($"{name} failed: {task.Exception!.GetBaseException()}");
            }

            WaitForTheContinuationToRecordItsThread(() => completedOn != null);
            completedOn.Should().BeSameAs(this.thread, $"{name} should complete on the host thread; it completed on a thread-pool thread, which WebGL doesn't have");
        }

        public void AssertOnHostThread(string what) =>
            Thread.CurrentThread.Should().BeSameAs(this.thread, $"{what} should run on the host thread, not on the thread pool");
    }

    /// <summary>Unity's main-thread context in miniature: posted callbacks run when the frame loop pumps it.</summary>
    private sealed class FrameContext : SynchronizationContext
    {
        private readonly Queue<(SendOrPostCallback Callback, object? State)> queue = new();

        public override void Post(SendOrPostCallback d, object? state)
        {
            lock (this.queue)
            {
                this.queue.Enqueue((d, state));
            }
        }

        public override void Send(SendOrPostCallback d, object? state) => throw new NotSupportedException();

        public void Pump()
        {
            (SendOrPostCallback Callback, object? State)[] batch;
            lock (this.queue)
            {
                batch = this.queue.ToArray();
                this.queue.Clear();
            }

            foreach (var (callback, state) in batch)
            {
                callback(state);
            }
        }
    }

    /// <summary>Awaitable that resumes on the next frame's pump.</summary>
    private readonly struct NextFrame(FrameContext context) : System.Runtime.CompilerServices.INotifyCompletion
    {
        public NextFrame GetAwaiter() => this;

        public bool IsCompleted => false;

        public void OnCompleted(Action continuation) => context.Post(_ => continuation(), null);

        public void GetResult()
        {
        }
    }

    /// <summary>
    /// Mirrors the Unity package's UnityWebRequestHandler: requests are answered on the host thread from the frame
    /// loop, and the task completes with no synchronization context current (InlineContinuations).
    /// </summary>
    private sealed class FakeBrowser : HttpMessageHandler
    {
        private readonly SingleThreadedHost host;
        private readonly List<(HttpRequestMessage Request, byte[]? Body, TaskCompletionSource<HttpResponseMessage> Completion)> inFlight = new();

        public FakeBrowser(SingleThreadedHost host)
        {
            this.host = host;
            this.Client = new HttpClient(this) { Timeout = Timeout.InfiniteTimeSpan };
        }

        public HttpClient Client { get; }

        public bool HasInFlight
        {
            get
            {
                lock (this.inFlight)
                {
                    return this.inFlight.Count > 0;
                }
            }
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.host.AssertOnHostThread($"sending {request.Method} {request.RequestUri!.AbsolutePath}");
            var body = request.Content == null ? null : await request.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            var completion = new TaskCompletionSource<HttpResponseMessage>();
            lock (this.inFlight)
            {
                this.inFlight.Add((request, body, completion));
            }

            return await completion.Task.ConfigureAwait(false);
        }

        public void Deliver()
        {
            List<(HttpRequestMessage Request, byte[]? Body, TaskCompletionSource<HttpResponseMessage> Completion)> due;
            lock (this.inFlight)
            {
                due = this.inFlight.ToList();
                this.inFlight.Clear();
            }

            foreach (var (request, _, completion) in due)
            {
                var response = Respond(request);
                var previous = SynchronizationContext.Current;
                SynchronizationContext.SetSynchronizationContext(null);
                try
                {
                    completion.TrySetResult(response);
                }
                finally
                {
                    SynchronizationContext.SetSynchronizationContext(previous);
                }
            }
        }

        private static HttpResponseMessage Respond(HttpRequestMessage request)
        {
            var path = request.RequestUri!.AbsolutePath;
            var query = request.RequestUri.Query;
            var (status, body, type) = (request.Method.Method, path) switch
            {
                ("POST", "/auth/v1/signup") => (HttpStatusCode.OK, UnconfirmedUserJson, "application/json"),
                ("POST", "/auth/v1/token") when query.Contains("grant_type=password") => (HttpStatusCode.OK, SessionJson(), "application/json"),
                ("POST", "/auth/v1/token") when query.Contains("grant_type=refresh_token") => (HttpStatusCode.OK, SessionJson(), "application/json"),
                ("GET", "/auth/v1/user") => (HttpStatusCode.OK, UserJson, "application/json"),
                ("POST", "/auth/v1/logout") => (HttpStatusCode.NoContent, string.Empty, "application/json"),
                ("GET", "/rest/v1/channels") => (HttpStatusCode.OK, """[{"id":1,"slug":"general","inserted_at":"2026-11-01T10:00:00"}]""", "application/json"),
                ("POST", "/storage/v1/object/avatars/a.bin") => (HttpStatusCode.OK, """{"Key":"avatars/a.bin","Id":"8d3a0e4c-7d1f-4a43-9a8e-2f4b3c5d6e7f"}""", "application/json"),
                ("GET", "/storage/v1/object/avatars/a.bin") => (HttpStatusCode.OK, "\u0001\u0002\u0003", "application/octet-stream"),
                ("POST", "/functions/v1/hello") => (HttpStatusCode.OK, """{"ok":true}""", "application/json"),
                _ => (HttpStatusCode.NotFound, $$"""{"message":"no fake route for {{request.Method}} {{path}}"}""", "application/json"),
            };
            var response = new HttpResponseMessage(status)
            {
                RequestMessage = request,
                Content = new ByteArrayContent(Encoding.UTF8.GetBytes(body)),
            };
            response.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(type);
            return response;
        }

        private const string UnconfirmedUserJson = """
            {"id":"3f0d6c1e-0b5e-4c47-8a51-6a2a3c6f9b10","aud":"authenticated","role":"authenticated","email":"player@example.com",
             "phone":"","app_metadata":{"provider":"email","providers":["email"]},"user_metadata":{},"identities":[],
             "created_at":"2026-11-01T10:00:00Z","updated_at":"2026-11-01T10:00:00Z","is_anonymous":false,
             "confirmation_sent_at":"2026-11-01T10:00:00Z"}
            """;

        private const string UserJson = """
            {"id":"3f0d6c1e-0b5e-4c47-8a51-6a2a3c6f9b10","aud":"authenticated","role":"authenticated","email":"player@example.com",
             "email_confirmed_at":"2026-11-01T10:05:00Z","confirmed_at":"2026-11-01T10:05:00Z","phone":"",
             "app_metadata":{"provider":"email","providers":["email"]},"user_metadata":{},"identities":[],
             "created_at":"2026-11-01T10:00:00Z","updated_at":"2026-11-01T10:05:00Z","is_anonymous":false}
            """;

        private static string SessionJson()
        {
            var expires = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds();
            var jwt = string.Join(".",
                Base64Url("""{"alg":"HS256","typ":"JWT"}"""),
                Base64Url($$"""{"sub":"3f0d6c1e-0b5e-4c47-8a51-6a2a3c6f9b10","role":"authenticated","exp":{{expires}},"session_id":"5b8f1d2a-3c4e-4f60-8a7b-9c0d1e2f3a4b"}"""),
                "signature");
            return $$"""
                {"access_token":"{{jwt}}","token_type":"bearer","expires_in":3600,"expires_at":{{expires}},
                 "refresh_token":"refresh-{{Guid.NewGuid():N}}","user":{{UserJson}}}
                """;
        }

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>A session store with no I/O, like PlayerPrefs.</summary>
    private sealed class MemoryPersistence : IGotrueSessionPersistence<Session>
    {
        private Session? session;

        public void SaveSession(Session session) => this.session = session;

        public void DestroySession() => this.session = null;

        public Session? LoadSession() => this.session;
    }
}