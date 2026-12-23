using System;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Supabase.Core.Http;

/// <summary>
/// Follows redirects as <see cref="HttpClientHandler"/> does, without the <c>apikey</c> header once a redirect leaves the
/// host. A browser follows redirects itself.
/// </summary>
internal sealed class RedirectHandler : HttpClientHandler
{
    private const string ApiKeyHeader = "apikey";
    private const int MaxRedirects = 50;

    internal RedirectHandler()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Create("BROWSER")))
            this.AllowAutoRedirect = false;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        for (var followed = 0; followed < MaxRedirects && TryRedirect(request, response); followed++)
        {
            response.Dispose();
            response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        return response;
    }

    internal static bool TryRedirect(HttpRequestMessage request, HttpResponseMessage response)
    {
        if (!IsRedirect(response.StatusCode) || response.Headers.Location is not { } location)
            return false;

        var source = request.RequestUri!;
        var target = new Uri(source, location);
        if (target.Scheme != source.Scheme && target.Scheme != Uri.UriSchemeHttps)
            return false;

        if (SwitchesToGet(request.Method, response.StatusCode))
        {
            request.Method = HttpMethod.Get;
            request.Content = null;
        }

        request.RequestUri = target;
        request.Headers.Authorization = null;
        if (!IsSameHost(source, target))
            request.Headers.Remove(ApiKeyHeader);
        return true;
    }

    private static bool IsRedirect(HttpStatusCode status) => (int)status is 300 or 301 or 302 or 303 or 307 or 308;

    private static bool SwitchesToGet(HttpMethod method, HttpStatusCode status) => (int)status switch
    {
        303 => method != HttpMethod.Head,
        300 or 301 or 302 => method == HttpMethod.Post,
        _ => false,
    };

    private static bool IsSameHost(Uri source, Uri target) =>
        source.Host == target.Host && (source.Port == target.Port || (source.IsDefaultPort && target.IsDefaultPort));
}
