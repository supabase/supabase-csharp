using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Http;

namespace Supabase.Postgrest.RenewAccessToken;

/// <summary>
/// The headers that authorize one request: the client's own, or with <c>Authorization: Bearer</c> replaced by the access
/// token the client attached. A token from <see cref="ClientOptions.RetrieveAccessToken"/> is asked for again when PostgREST
/// rejects it with <c>401</c>; a fixed token, or a request sent without a token, is never renewed.
/// </summary>
internal sealed class RequestAuthorization
{
    private const int MaxRenewals = 3;

    private readonly Func<CancellationToken, Task<string?>>? retrieveAccessToken;
    private readonly Dictionary<string, string> clientHeaders;
    private bool sendsRetrievedToken;

    private RequestAuthorization(Func<CancellationToken, Task<string?>>? retrieveAccessToken, Dictionary<string, string> clientHeaders)
    {
        this.retrieveAccessToken = retrieveAccessToken;
        this.clientHeaders = clientHeaders;
        this.Headers = clientHeaders;
    }

    /// <summary>The headers the next attempt sends.</summary>
    internal Dictionary<string, string> Headers { get; private set; }

    /// <summary>How the request renews a rejected token: at most three times, within the request's own retries.</summary>
    internal CredentialRenewal Renewal => new(MaxRenewals, this.RenewAsync);

    internal static async Task<RequestAuthorization> RetrieveAsync(ClientOptions options, Dictionary<string, string> headers, CancellationToken cancellationToken)
    {
        var authorization = new RequestAuthorization(options.RetrieveAccessToken, headers);
        if (options.FixedAccessToken is not null)
            authorization.Send(options.FixedAccessToken);
        else
            await authorization.RetrieveTokenAsync(cancellationToken).ConfigureAwait(false);

        return authorization;
    }

    private Task<bool> RenewAsync(CancellationToken cancellationToken) =>
        this.sendsRetrievedToken ? this.RetrieveTokenAsync(cancellationToken) : Task.FromResult(false);

    private async Task<bool> RetrieveTokenAsync(CancellationToken cancellationToken)
    {
        var accessToken = this.retrieveAccessToken is null ? null : await this.retrieveAccessToken(cancellationToken).ConfigureAwait(false);
        if (accessToken is null)
            return false;

        this.Send(accessToken);
        this.sendsRetrievedToken = true;
        return true;
    }

    private void Send(string accessToken) => this.Headers = WithBearer(this.clientHeaders, accessToken);

    private static Dictionary<string, string> WithBearer(Dictionary<string, string> headers, string accessToken)
    {
        var authorized = headers
            .Where(header => !string.Equals(header.Key, "Authorization", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(header => header.Key, header => header.Value);
        authorized["Authorization"] = $"Bearer {accessToken}";
        return authorized;
    }
}
