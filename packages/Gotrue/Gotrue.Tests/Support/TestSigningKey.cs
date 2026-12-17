#region

using System;
using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;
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

    /// <summary>
    ///     An RS256 key smaller than the platform's RSA will create (1024 bits on macOS), generated with BouncyCastle.
    /// </summary>
    internal static TestSigningKey Rs256BelowPlatformMinimum(int keySize, string kid = "key-1")
    {
        var generator = new RsaKeyPairGenerator();
        generator.Init(new RsaKeyGenerationParameters(BigInteger.ValueOf(65537), new SecureRandom(), keySize, 80));
        var pair = generator.GenerateKeyPair();
        var publicKey = (RsaKeyParameters) pair.Public;
        var jwk = new Jwk
        {
            Kty = "RSA", Kid = kid, Alg = "RS256", Use = "sig",
            N = TestJwt.Segment(publicKey.Modulus.ToByteArrayUnsigned()), E = TestJwt.Segment(publicKey.Exponent.ToByteArrayUnsigned()),
        };
        return new TestSigningKey(jwk, data =>
        {
            var signer = new RsaDigestSigner(new Sha256Digest());
            signer.Init(true, pair.Private);
            signer.BlockUpdate(data, 0, data.Length);
            return signer.GenerateSignature();
        });
    }

    /// <summary>An EC key for ES256, ES384 or ES512, on the curve and with the hash the algorithm fixes.</summary>
    internal static TestSigningKey Ec(string alg = "ES256", string kid = "key-1",
        DSASignatureFormat format = DSASignatureFormat.IeeeP1363FixedFieldConcatenation)
    {
        var (crv, curve, hash) = alg switch
        {
            "ES384" => ("P-384", ECCurve.NamedCurves.nistP384, HashAlgorithmName.SHA384),
            "ES512" => ("P-521", ECCurve.NamedCurves.nistP521, HashAlgorithmName.SHA512),
            _ => ("P-256", ECCurve.NamedCurves.nistP256, HashAlgorithmName.SHA256),
        };
        var ecdsa = ECDsa.Create(curve);
        var parameters = ecdsa.ExportParameters(false);
        var jwk = new Jwk
        {
            Kty = "EC", Kid = kid, Alg = alg, Use = "sig", Crv = crv,
            X = TestJwt.Segment(parameters.Q.X!), Y = TestJwt.Segment(parameters.Q.Y!),
        };
        return new TestSigningKey(jwk, data => ecdsa.SignData(data, hash, format));
    }

    internal string Token(string headerJson, string payloadJson)
    {
        var signedData = TestJwt.SignedData(headerJson, payloadJson);
        return $"{signedData}.{TestJwt.Segment(this.sign(Encoding.ASCII.GetBytes(signedData)))}";
    }
}