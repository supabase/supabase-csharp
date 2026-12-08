#region

using System;
using System.Security.Cryptography;
using System.Text;
using Supabase.Gotrue.Claims;

#endregion

namespace Gotrue.Tests.Support;

/// <summary>
///     An asymmetric key pair that signs test tokens and publishes its public half as a <see cref="Jwk" />.
/// </summary>
internal sealed class TestSigningKey
{
    private readonly Func<byte[], byte[]> sign;

    private TestSigningKey(Jwk jwk, Func<byte[], byte[]> sign)
    {
        this.Jwk = jwk;
        this.sign = sign;
    }

    internal Jwk Jwk { get; }

    internal static TestSigningKey Rs256(string kid = "key-1", int keySize = 2048)
    {
        var rsa = RSA.Create(keySize);
        var parameters = rsa.ExportParameters(false);
        var jwk = new Jwk
        {
            Kty = "RSA", Kid = kid, Alg = "RS256", Use = "sig",
            N = TestJwt.Segment(parameters.Modulus!), E = TestJwt.Segment(parameters.Exponent!),
        };
        return new TestSigningKey(jwk, data => rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    internal static TestSigningKey Es256(string kid = "key-1", string crv = "P-256",
        DSASignatureFormat format = DSASignatureFormat.IeeeP1363FixedFieldConcatenation)
    {
        var curve = crv switch
        {
            "P-384" => ECCurve.NamedCurves.nistP384,
            "P-521" => ECCurve.NamedCurves.nistP521,
            _ => ECCurve.NamedCurves.nistP256,
        };
        var ecdsa = ECDsa.Create(curve);
        var parameters = ecdsa.ExportParameters(false);
        var jwk = new Jwk
        {
            Kty = "EC", Kid = kid, Alg = "ES256", Use = "sig", Crv = crv,
            X = TestJwt.Segment(parameters.Q.X!), Y = TestJwt.Segment(parameters.Q.Y!),
        };
        return new TestSigningKey(jwk, data => ecdsa.SignData(data, HashAlgorithmName.SHA256, format));
    }

    internal string Token(string headerJson, string payloadJson)
    {
        var signedData = TestJwt.SignedData(headerJson, payloadJson);
        return $"{signedData}.{TestJwt.Segment(this.sign(Encoding.ASCII.GetBytes(signedData)))}";
    }
}