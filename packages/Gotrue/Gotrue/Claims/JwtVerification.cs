using System;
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
    // Some platforms, like Unity, have no ECDsa. ES256 tokens are verified on the server there.
    private static readonly bool EcdsaAvailable = IsEcdsaAvailable();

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

    internal static bool CanVerify(string? alg) => CanVerify(alg, EcdsaAvailable);

    internal static bool CanVerify(string? alg, bool ecdsaAvailable) => alg == "RS256" || (alg == "ES256" && ecdsaAvailable);

    internal static void VerifySignature(DecodedJwt token, Jwk jwk)
    {
        if (!JwsSignature.IsValid(token, jwk))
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

    private static bool IsEcdsaAvailable()
    {
        try
        {
            ECDsa.Create().Dispose();
            return true;
        }
        // Any failure means no ECDsa. It must not escape the static initializer.
        catch (Exception)
        {
            return false;
        }
    }
}
