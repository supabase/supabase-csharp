using System;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace AspNetCore.Authentication.Tests.Support;

/// <summary>
/// A key a fake Supabase project signs tokens with, and the public JWK it publishes for it.
/// </summary>
internal sealed record SigningKey(SigningCredentials Credentials, object? PublicJwk)
{
    internal static SigningKey Es256(string? keyId = null)
    {
        var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var key = new ECDsaSecurityKey(ecdsa) { KeyId = keyId ?? NewKeyId() };
        var point = ecdsa.ExportParameters(false).Q;
        return new SigningKey(new SigningCredentials(key, SecurityAlgorithms.EcdsaSha256),
            new { kty = "EC", crv = "P-256", alg = "ES256", use = "sig", kid = key.KeyId, x = Base64UrlEncoder.Encode(point.X), y = Base64UrlEncoder.Encode(point.Y) });
    }

    internal static SigningKey Rs256()
    {
        var rsa = RSA.Create(2048);
        var key = new RsaSecurityKey(rsa) { KeyId = NewKeyId() };
        var parameters = rsa.ExportParameters(false);
        return new SigningKey(new SigningCredentials(key, SecurityAlgorithms.RsaSha256),
            new { kty = "RSA", alg = "RS256", use = "sig", kid = key.KeyId, n = Base64UrlEncoder.Encode(parameters.Modulus), e = Base64UrlEncoder.Encode(parameters.Exponent) });
    }

    internal static SigningKey LegacyJwtSecret(string secret, string? keyId = null) =>
        new(new SigningCredentials(new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(secret)) { KeyId = keyId }, SecurityAlgorithms.HmacSha256), null);

    internal string KeyId => this.Credentials.Key.KeyId;

    private static string NewKeyId() => Guid.NewGuid().ToString();
}
