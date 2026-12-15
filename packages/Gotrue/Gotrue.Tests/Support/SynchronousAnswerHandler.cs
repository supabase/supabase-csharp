#region

using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

#endregion

namespace Gotrue.Tests.Support;

/// <summary>
///     Answers every request with the same JSON body without yielding, so the SDK continues on the caller's thread
///     and context after the request, as a cached or in-process transport would let it.
/// </summary>
internal sealed class SynchronousAnswerHandler(string body) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
}
