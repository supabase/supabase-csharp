using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using Supabase.Gotrue.Exceptions;
using static Supabase.Gotrue.Exceptions.FailureHint.Reason;

namespace Supabase.Gotrue.Claims;

/// <summary>
/// Decoding, expiry and signature checks behind GetClaimsAsync.
/// </summary>
internal static class JwtVerification
{
    // Some platforms, like Unity, have no ECDsa, and others lack some curves. Those tokens are verified on the server.
    private static readonly string[] AvailableCurves = new[]
    {
        (Name: "P-256", Curve: ECCurve.NamedCurves.nistP256),
        (Name: "P-384", Curve: ECCurve.NamedCurves.nistP384),
        (Name: "P-521", Curve: ECCurve.NamedCurves.nistP521),
    }.Where(named => IsCurveAvailable(named.Curve)).Select(named => named.Name).ToArray();

    internal static DecodedJwt Decode(string token)
    {
        try
        {
            return DecodedJwt.Read(token);
        }
        catch (ArgumentException ex)
        {
            throw new GotrueException("The token could not be read as a JWT.", InvalidJwt, ex);
        }
    }

    internal static void ValidateExpiry(DecodedJwt token)
    {
        if (token.ExpiresAt is not { } expiresAt)
        {
            throw new GotrueException("The token is missing the exp claim.", InvalidJwt);
        }
        if (expiresAt <= DateTime.UtcNow)
        {
            throw new GotrueException("The token has expired.", InvalidJwt);
        }
    }

    internal static bool CanVerify(string? alg) => CanVerify(alg, AvailableCurves.Contains);

    /// <summary>Whether the algorithm is verified locally, given which curves the platform's ECDsa has.</summary>
    internal static bool CanVerify(string? alg, Func<string, bool> curveAvailable) => alg switch
    {
        "RS256" => true,
        "ES256" => curveAvailable("P-256"),
        "ES384" => curveAvailable("P-384"),
        "ES512" => curveAvailable("P-521"),
        _ => false,
    };

    /// <summary>
    /// The algorithm the key verifies with, bound from the key and never from the token header: the key's alg must
    /// agree with the algorithm its kty and crv imply. Null when the key cannot be bound, which means server
    /// verification.
    /// </summary>
    internal static string? Bind(Jwk jwk) => Bind(jwk, CanVerify);

    internal static string? Bind(Jwk jwk, Func<string?, bool> canVerify)
    {
        var implied = jwk.Kty switch
        {
            "RSA" => "RS256",
            "EC" => jwk.Crv switch
            {
                "P-256" => "ES256",
                "P-384" => "ES384",
                "P-521" => "ES512",
                _ => null,
            },
            _ => null,
        };
        if (jwk.Alg != null && jwk.Alg != implied)
        {
            return null;
        }
        return canVerify(implied) ? implied : null;
    }

    /// <summary>Verifies the token with the bound algorithm, which the token's own alg must name.</summary>
    internal static void VerifySignature(DecodedJwt token, Jwk jwk, string alg)
    {
        if (token.Alg != alg || !JwsSignature.IsValid(token, jwk, alg))
        {
            throw new GotrueException("The token could not be verified.", InvalidJwt);
        }
    }

    internal static GetClaimsResponse BuildResponse(DecodedJwt token) =>
        new GetClaimsResponse
        {
            Claims = Deserialize<JwtClaims>(token.RawPayload),
            Header = Deserialize<JwtHeader>(token.RawHeader),
            Signature = DecodeSignature(token.RawSignature),
        };

    /// <summary>Decodes the signature segment; one that is not base64url is an invalid token, like an unreadable payload.</summary>
    private static byte[] DecodeSignature(string segment)
    {
        try
        {
            return Base64Url.Decode(segment);
        }
        catch (FormatException ex)
        {
            throw new GotrueException("The token's signature could not be read.", InvalidJwt, ex);
        }
    }

    /// <summary>
    /// Deserializes a payload segment. Claim names are case sensitive (RFC 7519 §7.3). An encrypted token has
    /// no readable payload.
    /// </summary>
    private static T Deserialize<T>(string? segment)
    {
        if (segment == null)
        {
            throw new GotrueException("The token's claims could not be read.", InvalidJwt);
        }
        try
        {
            return JsonSerializer.Deserialize<T>(Base64Url.Decode(segment))!;
        }
        catch (JsonException ex)
        {
            throw new GotrueException("The token's claims could not be read.", InvalidJwt, ex);
        }
    }

    private static bool IsCurveAvailable(ECCurve curve)
    {
        try
        {
            // Stryker disable once Statement : disposing the probe key has no observable effect
            ECDsa.Create(curve).Dispose();
            return true;
        }
        // Any failure means no ECDsa or no such curve. It must not escape the static initializer.
        catch (Exception)
        {
            return false;
        }
    }
}
