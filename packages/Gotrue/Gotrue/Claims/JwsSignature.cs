using System;
using System.Security.Cryptography;

namespace Supabase.Gotrue.Claims;

/// <summary>
/// RS256 and ES256 signature checks (RFC 7518 §3.3, §3.4) against a public JWK, using only the platform's
/// RSA and ECDsa.
/// </summary>
internal static class JwsSignature
{
    /// <summary>The smallest RSA modulus accepted, in bits, as supabase-swift enforces.</summary>
    private const int MinimumRsaKeySize = 2048;

    /// <summary>
    /// Whether the token's signature verifies against the key. A key of the wrong type, a malformed key or
    /// signature, an RSA key under 2048 bits, an ES256 key on a curve other than P-256, an encrypted token, or an
    /// algorithm other than RS256 and ES256 all mean it does not.
    /// </summary>
    internal static bool IsValid(DecodedJwt token, Jwk jwk)
    {
        if (token.RawPayload == null)
        {
            return false;
        }
        try
        {
            var signature = Base64Url.Decode(token.RawSignature);
            return token.Alg switch
            {
                "RS256" => VerifyRs256(token.SigningInput, signature, jwk),
                "ES256" => VerifyEs256(token.SigningInput, signature, jwk),
                _ => false,
            };
        }
        catch (Exception ex) when (IsUnusableKeyOrSignature(ex))
        {
            return false;
        }
    }

    private static bool IsUnusableKeyOrSignature(Exception ex) =>
        ex is FormatException or ArgumentException or CryptographicException or NotSupportedException;

    private static bool VerifyRs256(byte[] signingInput, byte[] signature, Jwk jwk)
    {
        if (jwk.Kty != "RSA" || jwk.N == null || jwk.E == null)
        {
            return false;
        }
        var modulus = Base64Url.Decode(jwk.N);
        var exponent = Base64Url.Decode(jwk.E);
        if (modulus.Length == 0 || exponent.Length == 0)
        {
            return false;
        }
        using var rsa = RSA.Create();
        rsa.ImportParameters(new RSAParameters { Modulus = modulus, Exponent = exponent });
        return rsa.KeySize >= MinimumRsaKeySize &&
               rsa.VerifyData(signingInput, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    }

    /// <summary>
    /// Verifies an ES256 signature, which RFC 7518 §3.4 defines on P-256 only. JWS carries ECDSA signatures as
    /// IEEE P1363 r||s, the format VerifyData expects.
    /// </summary>
    private static bool VerifyEs256(byte[] signingInput, byte[] signature, Jwk jwk)
    {
        if (jwk.Kty != "EC" || jwk.Crv != "P-256" || jwk.X == null || jwk.Y == null)
        {
            return false;
        }
        var point = new ECPoint { X = Base64Url.Decode(jwk.X), Y = Base64Url.Decode(jwk.Y) };
        if (point.X.Length == 0 || point.Y.Length == 0)
        {
            return false;
        }
        using var ecdsa = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = point });
        return ecdsa.VerifyData(signingInput, signature, HashAlgorithmName.SHA256);
    }
}
