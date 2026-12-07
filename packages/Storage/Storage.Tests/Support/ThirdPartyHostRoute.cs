using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Storage.Tests.Support;

/// <summary>
/// Sends the requests for <paramref name="host"/> to <paramref name="server"/> instead, so a test server can answer as a third
/// party the SDK must not send trace context to.
/// </summary>
public sealed class ThirdPartyHostRoute(string host, Uri server) : DelegatingHandler(new HttpClientHandler())
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (string.Equals(request.RequestUri!.Host, host, StringComparison.OrdinalIgnoreCase))
            request.RequestUri = new UriBuilder(request.RequestUri) { Host = server.Host, Port = server.Port }.Uri;

        return base.SendAsync(request, cancellationToken);
    }
}
