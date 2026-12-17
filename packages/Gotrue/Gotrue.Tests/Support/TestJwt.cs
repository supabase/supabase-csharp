#region

using System.Text;
using Microsoft.IdentityModel.Tokens;

#endregion

namespace Gotrue.Tests.Support;

/// <summary>
///     Mints compact JWTs from raw header and payload JSON, so a test controls every byte the SDK decodes,
///     including shapes a JWT library would refuse to write. Signing uses the platform's RSA and ECDsa directly.
/// </summary>
internal static class TestJwt
{
    /// <summary>2100-01-01T00:00:00Z, an expiry that never lapses during a test run.</summary>
    internal const long FarFuture = 4102444800;

    internal const string Rs256Header = """{"alg":"RS256","kid":"key-1","typ":"JWT"}""";

    internal const string Es256Header = """{"alg":"ES256","kid":"key-1","typ":"JWT"}""";

    internal static string Header(string alg) => $$"""{"alg":"{{alg}}","kid":"key-1","typ":"JWT"}""";

    internal static string Segment(string json) => Base64UrlEncoder.Encode(Encoding.UTF8.GetBytes(json));

    internal static string Segment(byte[] bytes) => Base64UrlEncoder.Encode(bytes);

    /// <summary>A token with a placeholder signature, for paths that never verify it.</summary>
    internal static string Unsigned(string payloadJson, string headerJson = Rs256Header) =>
        $"{Segment(headerJson)}.{Segment(payloadJson)}.c2lnbmF0dXJl";

    /// <summary>A five-segment, JWE-shaped token: only the header is readable.</summary>
    internal static string Encrypted() =>
        $"{Segment("""{"alg":"RSA-OAEP","enc":"A256GCM"}""")}.a2V5.aXY.Y2lwaGVy.dGFn";

    internal static string SignedData(string headerJson, string payloadJson) => $"{Segment(headerJson)}.{Segment(payloadJson)}";
}