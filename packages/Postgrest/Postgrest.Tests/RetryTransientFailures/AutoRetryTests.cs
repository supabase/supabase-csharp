using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using static Supabase.Postgrest.Constants;

namespace Postgrest.Tests.RetryTransientFailures;

/// <summary>
///     Against the live stack, with the first answer lost on a caller-supplied <see cref="HttpClient" />: a read is
///     sent again and returns the rows, and a write is sent once, so it takes effect once
///     (database.configuration.auto_retry).
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class AutoRetryTests
{
    private const string SeededUser = "supabot";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task Get_ShouldReturnTheRows_GivenTheFirstAttemptLostItsConnection()
    {
        var handler = new FirstAnswerLost(() => throw new HttpRequestException("connection reset"));
        var users = await Client(handler).Table<User>().Filter("username", Operator.Equals, SeededUser).Get(this.TestContext.CancellationToken);
        users.Models.Should().ContainSingle("a read that lost its connection is sent again")
            .Which.Username.Should().Be(SeededUser);
    }

    [TestMethod]
    public async Task Get_ShouldCountTheRetry_GivenTheFirstAttemptLostItsConnection()
    {
        var handler = new FirstAnswerLost(() => throw new HttpRequestException("connection reset"));
        await Client(handler).Table<User>().Filter("username", Operator.Equals, SeededUser).Get(this.TestContext.CancellationToken);
        handler.RetryCounts.Should().Equal([null, "1"], "the first retry carries X-Retry-Count: 1 and the first attempt none");
    }

    [TestMethod]
    public async Task Insert_ShouldWriteTheRowOnce_GivenTheServiceAnswerWasUnavailable()
    {
        var username = $"auto-retry-{Guid.NewGuid():N}";
        var handler = new FirstAnswerLost(() => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        try
        {
            var insert = () => Client(handler).Table<User>().Insert(new User { Username = username, Status = "ONLINE" },
                cancellationToken: this.TestContext.CancellationToken);
            await insert.Should().ThrowAsync<PostgrestException>();
            (await LocalStack.Client().Table<User>().Filter("username", Operator.Equals, username).Get(this.TestContext.CancellationToken))
                .Models.Should().ContainSingle("the SDK never sends a write twice, so the row PostgREST wrote is the only one");
        }
        finally
        {
            await LocalStack.Client().Table<User>().Filter("username", Operator.Equals, username).Delete();
        }
    }

    private static Client Client(HttpMessageHandler handler) =>
        LocalStack.Client(new ClientOptions { HttpClient = new HttpClient(handler) });

    private sealed class FirstAnswerLost(Func<HttpResponseMessage> replacement) : DelegatingHandler(new HttpClientHandler())
    {
        private const string RetryCountHeader = "X-Retry-Count";

        private readonly ConcurrentQueue<string?> retryCounts = new();

        internal string?[] RetryCounts => this.retryCounts.ToArray();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.retryCounts.Enqueue(request.Headers.TryGetValues(RetryCountHeader, out var values) ? values.Single() : null);
            var response = await base.SendAsync(request, cancellationToken);
            if (this.retryCounts.Count > 1)
                return response;

            response.Dispose();
            return replacement();
        }
    }
}
