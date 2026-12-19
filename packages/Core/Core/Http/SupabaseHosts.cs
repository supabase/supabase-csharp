using System;
using System.Linq;

namespace Supabase.Core.Http;

internal static class SupabaseHosts
{
    private static readonly string[] PlatformDomains = [".supabase.co", ".supabase.in"];
    private static readonly string[] LoopbackHosts = ["localhost", "127.0.0.1", "::1"];

    /// <summary>
    /// Whether <paramref name="requestUri"/> is on the host of <paramref name="serviceUrl"/>, a Supabase platform host or a
    /// loopback host: the only hosts the SDK sends trace context to.
    /// </summary>
    internal static bool Serve(Uri requestUri, Uri serviceUrl)
    {
        var host = requestUri.DnsSafeHost;
        return IsSameHost(host, serviceUrl.DnsSafeHost) || IsPlatformHost(host) || LoopbackHosts.Any(loopback => IsSameHost(host, loopback));
    }

    private static bool IsSameHost(string host, string other) => string.Equals(host, other, StringComparison.OrdinalIgnoreCase);

    internal static bool IsPlatformHost(string host) => PlatformDomains.Any(domain => host.EndsWith(domain, StringComparison.OrdinalIgnoreCase));
}
