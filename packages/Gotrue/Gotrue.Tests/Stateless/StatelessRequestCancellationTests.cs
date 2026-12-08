#region

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using Supabase.TestSupport;
using static Supabase.Gotrue.StatelessClient;
using StatelessClient = Supabase.Gotrue.StatelessClient;
using WireRequest = WireMock.RequestBuilders.Request;

#endregion

namespace Gotrue.Tests.Stateless;

/// <summary>
///     Contract tests for cancelling a stateless request while it is in flight.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class StatelessRequestCancellationTests
{
    private const string ServiceKey = "service-role-jwt";
    private const string UserId = "user-1";
    private const string Email = "managed@example.com";
    private const string Password = "a-password";
    private const string UserBody = """{ "id": "user-1" }""";
    private const string UsersBody = """{ "users": [] }""";

    private delegate Task Request(StatelessClient client, StatelessClientOptions options, CancellationToken cancellationToken);

    private static IEnumerable<object[]> Requests() =>
        new (string Name, string Body, Request Send)[]
        {
            ("SettingsAsync", "{}", (client, options, token) => client.SettingsAsync(options, token)),
            ("CreateUserAsync attributes", UserBody, (client, options, token) => client.CreateUserAsync(ServiceKey, options, new AdminUserAttributes(), token)),
            ("CreateUserAsync an email and password", UserBody, (client, options, token) => client.CreateUserAsync(ServiceKey, options, Email, Password, cancellationToken: token)),
            ("GetUserByIdAsync", UserBody, (client, options, token) => client.GetUserByIdAsync(ServiceKey, options, UserId, token)),
            ("ListUsersAsync", UsersBody, (client, options, token) => client.ListUsersAsync(ServiceKey, options, cancellationToken: token)),
            ("UpdateUserByIdAsync", UserBody, (client, options, token) => client.UpdateUserByIdAsync(ServiceKey, options, UserId, new AdminUserAttributes(), token)),
            ("DeleteUserAsync", "{}", (client, options, token) => client.DeleteUserAsync(UserId, ServiceKey, options, cancellationToken: token)),
        }.Select(request => new object[] { request.Name, request.Body, request.Send });

#pragma warning disable CS0618 // pins the still-shipping obsolete members until they are removed in v9
    private static IEnumerable<object[]> ObsoleteRequests() =>
        new (string Name, string Body, Request Send)[]
        {
            ("Settings", "{}", (client, options, _) => client.Settings(options)),
            ("CreateUser attributes", UserBody, (client, options, _) => client.CreateUser(ServiceKey, options, new AdminUserAttributes())),
            ("CreateUser an email and password", UserBody, (client, options, _) => client.CreateUser(ServiceKey, options, Email, Password)),
            ("GetUserById", UserBody, (client, options, _) => client.GetUserById(ServiceKey, options, UserId)),
            ("ListUsers", UsersBody, (client, options, _) => client.ListUsers(ServiceKey, options)),
            ("UpdateUserById", UserBody, (client, options, _) => client.UpdateUserById(ServiceKey, options, UserId, new AdminUserAttributes())),
            ("DeleteUser", "{}", (client, options, _) => client.DeleteUser(UserId, ServiceKey, options)),
        }.Select(request => new object[] { request.Name, request.Body, request.Send });
#pragma warning restore CS0618

    [TestMethod]
    [DynamicData(nameof(Requests))]
    public async Task Requests_ShouldStop_GivenTheTokenIsCancelledInFlight(string name, string body, object request)
    {
        using var cancellation = new CancellationTokenSource();
        using var http = new HttpClient(new CancelledInFlight(cancellation));
        await FluentActions.Awaiting(() => Send(request, http, cancellation.Token))
            .Should().ThrowAsync<OperationCanceledException>($"{name} hands its token to the request");
    }

    [TestMethod]
    [DynamicData(nameof(Requests))]
    [DynamicData(nameof(ObsoleteRequests))]
    public void Requests_ShouldComplete_GivenACallerBlockingOnThem(string name, string body, object request)
    {
        using var http = new HttpClient(new AnsweredLater(body));
        BlockingCaller.Completes(() => Send(request, http, CancellationToken.None))
            .Should().BeTrue($"{name} never resumes on the caller's synchronization context");
    }

    [TestMethod]
    [DynamicData(nameof(ObsoleteRequests))]
    public async Task ObsoleteRequests_ShouldReachTheServer(string name, string body, object request)
    {
        using var server = new MockGotrueServer();
        server.StubJson(WireRequest.Create(), body);
        await ((Request) request)(new StatelessClient(), new StatelessClientOptions { Url = server.Url }, CancellationToken.None);
        server.VerifySingleReceivedRequest();
    }

    private static Task Send(object request, HttpClient http, CancellationToken cancellationToken) =>
        ((Request) request)(new StatelessClient(), new StatelessClientOptions { Url = "http://localhost/auth/v1", HttpClient = http }, cancellationToken);

    private sealed class CancelledInFlight(CancellationTokenSource cancellation) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellation.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    private sealed class AnsweredLater(string body) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(1, cancellationToken).ConfigureAwait(false);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
        }
    }
}
