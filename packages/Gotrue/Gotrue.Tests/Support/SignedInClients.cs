#region

using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

#endregion

namespace Gotrue.Tests.Support;

/// <summary>
///     Clients that already hold a session, obtained through a stubbed password sign-in on the mock server.
/// </summary>
internal static class SignedInClients
{
    internal const string AccessToken = "signed-in-access-token";
    internal const string RefreshToken = "signed-in-refresh-token";
    internal const string UserId = "user-id-signed-in";

    internal const string UserJson = $$"""{ "id": "{{UserId}}", "aud": "authenticated", "email": "signed-in@example.com", "email_confirmed_at": "2026-06-26T06:08:11Z" }""";

    internal const string SessionJson = $$"""
        { "access_token": "{{AccessToken}}", "refresh_token": "{{RefreshToken}}", "token_type": "bearer", "expires_in": 3600, "user": {{UserJson}} }
        """;

    internal static string AnotherUsersSession => Fixture("another_user_session.json");

    internal static string VerifiedSession => Fixture("mfa_verified_session.json");

    internal static string MfaChallenge => Fixture("mfa_challenge.json");

    internal static async Task<IGotrueClient<User, Session>> Create(MockGotrueServer server, HttpClient? httpClient = null)
    {
        server.Given(Request.Create().WithPath("/token").WithParam("grant_type", "password").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody(SessionJson));
        var client = TestClients.Against(server, httpClient: httpClient);
        await client.SignInWithPassword("signed-in@example.com", "password");
        return client;
    }

    internal static void StubJson(this MockGotrueServer server, IRequestBuilder request, string body) =>
        server.Given(request).RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody(body));

    internal static void StubLogout(this MockGotrueServer server) =>
        server.Given(Request.Create().WithPath("/logout").UsingPost()).RespondWith(Response.Create().WithStatusCode(204));

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Common", "Data", name));
}
