using System;
using System.Threading;
using System.Threading.Tasks;

namespace Supabase.Core.Http;

/// <summary>
/// How <see cref="RetryExecutor"/> renews a credential the server rejected with <c>401</c> before sending the request again.
/// A renewal spends a retry of the request's <see cref="RetryRule"/>, and at most <see cref="MaxRenewals"/> are spent on renewals.
/// </summary>
/// <param name="MaxRenewals">The most re-sends of one request that a renewal may cause.</param>
/// <param name="RenewAsync">Renews the credential the next attempt sends, and says whether the request should be sent again.</param>
internal sealed record CredentialRenewal(int MaxRenewals, Func<CancellationToken, Task<bool>> RenewAsync);
