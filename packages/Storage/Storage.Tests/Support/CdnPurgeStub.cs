using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace Storage.Tests.Support;

/// <summary>
///     The CDN purge stub that <c>scripts/dev/enable-storage-test-features.sh</c> starts. Storage sends it every purge it
///     issues; it records them and gives them back, so a test can assert what Storage asked the CDN to purge.
/// </summary>
public sealed class CdnPurgeStub
{
    private static readonly HttpClient Http = new() { BaseAddress = new System.Uri("http://127.0.0.1:54329") };

    /// <summary>Forgets the purges recorded so far.</summary>
    public static Task ClearAsync() => Http.DeleteAsync("/requests");

    /// <summary>The bodies of the purges recorded since the last <see cref="ClearAsync" />, as the stub received them.</summary>
    public static async Task<JsonElement[]> PurgesAsync()
    {
        using var recorded = JsonDocument.Parse(await Http.GetStringAsync("/requests"));
        return recorded.RootElement.EnumerateArray().Select(entry => entry.GetProperty("body").Clone()).ToArray();
    }
}
