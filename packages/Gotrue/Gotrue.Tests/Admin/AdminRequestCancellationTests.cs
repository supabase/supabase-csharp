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
using Supabase.Gotrue.Mfa;
using Supabase.TestSupport;
using WireRequest = WireMock.RequestBuilders.Request;

#endregion

namespace Gotrue.Tests.Admin;

/// <summary>
///     Contract tests for cancelling an admin request while it is in flight.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class AdminRequestCancellationTests
{
    private const string ServiceKey = "service-role-jwt";
    private const string UserJwt = "user-jwt";
    private const string UserId = "user-1";
    private const string FactorId = "factor-1";
    private const string Email = "managed@example.com";
    private const string Password = "a-password";
    private const string UserBody = """{ "id": "user-1" }""";
    private const string UsersBody = """{ "users": [] }""";
    private const string FactorsBody = "[]";

    private delegate Task Request(AdminClient admin, CancellationToken cancellationToken);

    private static IEnumerable<object[]> Requests() =>
        new (string Name, string Body, Request Send)[]
        {
            ("GetUserByIdAsync", UserBody, (admin, token) => admin.GetUserByIdAsync(UserId, token)),
            ("GetUserAsync", UserBody, (admin, token) => admin.GetUserAsync(UserJwt, token)),
            ("InviteUserByEmailAsync", "{}", (admin, token) => admin.InviteUserByEmailAsync(Email, cancellationToken: token)),
            ("DeleteUserAsync", "{}", (admin, token) => admin.DeleteUserAsync(UserId, cancellationToken: token)),
            ("CreateUserAsync attributes", UserBody, (admin, token) => admin.CreateUserAsync(new AdminUserAttributes(), token)),
            ("CreateUserAsync an email and password", UserBody, (admin, token) => admin.CreateUserAsync(Email, Password, cancellationToken: token)),
            ("ListUsersAsync", UsersBody, (admin, token) => admin.ListUsersAsync(cancellationToken: token)),
            ("UpdateUserByIdAsync", UserBody, (admin, token) => admin.UpdateUserByIdAsync(UserId, new AdminUserAttributes(), token)),
            ("GenerateLinkAsync", "{}", (admin, token) => admin.GenerateLinkAsync(new GenerateLinkOptions(GenerateLinkOptions.LinkType.MagicLink, Email), token)),
            ("ListFactorsAsync", FactorsBody, (admin, token) => admin.ListFactorsAsync(new MfaAdminListFactorsParams { UserId = UserId }, token)),
            ("DeleteFactorAsync", "{}", (admin, token) => admin.DeleteFactorAsync(new MfaAdminDeleteFactorParams { UserId = UserId, Id = FactorId }, token)),
        }.Select(request => new object[] { request.Name, request.Body, request.Send });

#pragma warning disable CS0618 // pins the still-shipping obsolete members until they are removed in v9
    private static IEnumerable<object[]> ObsoleteRequests() =>
        new (string Name, string Body, Request Send)[]
        {
            ("GetUserById", UserBody, (admin, _) => admin.GetUserById(UserId)),
            ("GetUser", UserBody, (admin, _) => admin.GetUser(UserJwt)),
            ("InviteUserByEmail", "{}", (admin, _) => admin.InviteUserByEmail(Email)),
            ("DeleteUser", "{}", (admin, _) => admin.DeleteUser(UserId)),
            ("CreateUser attributes", UserBody, (admin, _) => admin.CreateUser(new AdminUserAttributes())),
            ("CreateUser an email and password", UserBody, (admin, _) => admin.CreateUser(Email, Password)),
            ("ListUsers", UsersBody, (admin, _) => admin.ListUsers()),
            ("UpdateUserById", UserBody, (admin, _) => admin.UpdateUserById(UserId, new AdminUserAttributes())),
            ("GenerateLink", "{}", (admin, _) => admin.GenerateLink(new GenerateLinkOptions(GenerateLinkOptions.LinkType.MagicLink, Email))),
            ("ListFactors", FactorsBody, (admin, _) => admin.ListFactors(new MfaAdminListFactorsParams { UserId = UserId })),
            ("DeleteFactor", "{}", (admin, _) => admin.DeleteFactor(new MfaAdminDeleteFactorParams { UserId = UserId, Id = FactorId })),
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
        await ((Request) request)(new AdminClient(ServiceKey, new ClientOptions { Url = server.Url }), CancellationToken.None);
        server.VerifySingleReceivedRequest();
    }

    private static Task Send(object request, HttpClient http, CancellationToken cancellationToken) =>
        ((Request) request)(new AdminClient(ServiceKey, new ClientOptions { Url = "http://localhost/auth/v1", HttpClient = http }), cancellationToken);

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
