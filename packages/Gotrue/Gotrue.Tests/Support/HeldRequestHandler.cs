#region

using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

#endregion

namespace Gotrue.Tests.Support;

/// <summary>
///     Passes every request on to the mock server, but holds the ones to <c>heldPath</c> until the test releases them,
///     so the test can change the client's session while that answer is still in flight.
/// </summary>
internal sealed class HeldRequestHandler(string heldPath) : DelegatingHandler(new HttpClientHandler())
{
    private static readonly TimeSpan HandlerTimeout = TimeSpan.FromSeconds(10);

    private readonly TaskCompletionSource<bool> arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<bool> released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Waits for the held request, runs <paramref name="meanwhile" />, then lets the answer through.</summary>
    internal async Task ReleaseAfter(Func<Task> meanwhile)
    {
        await this.arrived.Task.WaitAsync(HandlerTimeout);
        await meanwhile();
        this.released.TrySetResult(true);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri!.AbsolutePath.EndsWith(heldPath, StringComparison.Ordinal))
        {
            this.arrived.TrySetResult(true);
            await this.released.Task.WaitAsync(HandlerTimeout, cancellationToken).ConfigureAwait(false);
        }
        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
