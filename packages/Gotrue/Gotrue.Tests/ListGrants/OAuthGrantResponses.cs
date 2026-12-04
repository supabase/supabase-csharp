using System;
using System.IO;

namespace Gotrue.Tests.ListGrants;

internal static class OAuthGrantResponses
{
    internal static string Grants => Read("oauth_grants.json");

    private static string Read(string name) =>
        File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ListGrants", "Data", name));
}
