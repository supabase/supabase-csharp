using System;
using System.IO;

namespace Gotrue.Tests.GetAuthorizationDetails;

internal static class OAuthAuthorizationResponses
{
    internal static string Details => Read("authorization_details.json");

    internal static string Redirect => Read("authorization_redirect.json");

    private static string Read(string name) =>
        File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GetAuthorizationDetails", "Data", name));
}
