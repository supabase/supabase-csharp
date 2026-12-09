using System;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http;

namespace Supabase.Core.Http;

/// <summary>Builds the fallback <see cref="HttpClient"/> a package uses when a consumer hasn't injected one.</summary>
[SuppressMessage("ApiDesign", "RS0030:Do not use banned APIs", Justification = "The platform default: hosts without System.Net networking (Unity WebGL) inject their own HttpClient instead.")]
public static class DefaultHttpClientFactory
{
    /// <summary>Creates a client with the given timeout (BCL default, 100s, when null) and optional proxy.</summary>
    public static HttpClient Create(TimeSpan? timeout = null, IWebProxy? proxy = null)
    {
        var handler = CreateHandler(proxy);
        return timeout.HasValue ? new HttpClient(handler) { Timeout = timeout.Value } : new HttpClient(handler);
    }

    internal static HttpClientHandler CreateHandler(IWebProxy? proxy)
    {
        var handler = new HttpClientHandler();
        if (proxy != null)
            handler.Proxy = proxy;
        return handler;
    }
}
