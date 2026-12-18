#region

using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Gotrue.Tests.Support;
using Microsoft.IdentityModel.Tokens;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using Supabase.Gotrue.Claims;
using Supabase.Gotrue.Exceptions;
using Supabase.Gotrue.Interfaces;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using static Gotrue.Tests.Support.TestJwt;
using static Supabase.Gotrue.Exceptions.FailureHint.Reason;

#endregion

namespace Gotrue.Tests.Claims;

/// <summary>
///     Pins which token and key shapes GetClaimsAsync accepts, and how it decodes them: typed claim values,
///     header fields and signature bytes, the tokens refused before any request, which RS256 and ECDSA key and
///     signature variations verify locally, and which keys cannot be bound and take the server fallback.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class GetClaimsTokenFormatTests
{
    private static readonly string Payload = $$"""{"sub":"user-123","exp":{{FarFuture}}}""";

    private MockGotrueServer server = null!;
    private IGotrueClient<User, Session> client = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        this.server = new MockGotrueServer();
        this.client = TestClients.Against(this.server);
        this.server.Given(Request.Create().WithPath("/user").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("{}"));
    }

    [TestCleanup]
    public void TestCleanup() => this.server.Dispose();

    [TestMethod]
    public async Task GetClaimsAsync_ShouldDecodeClaimValuesAsSigned()
    {
        var key = TestSigningKey.Rs256();
        var token = key.Token(Rs256Header, $$"""
            {"sub":"user-123","exp":{{FarFuture}},"iat":4102441200,"aud":"authenticated","role":"authenticated","aal":"aal1",
             "session_id":"session-1","count":42,"ratio":1.5,"verified":true,"groups":["a","b"],"meta":{"plan":"pro","tags":[1,null]},"nothing":null}
            """);
        var response = await this.client.GetClaimsAsync(token, WithKeys(key.Jwk));
        using (new AssertionScope())
        {
            response.Claims.Exp.Should().Be(FarFuture);
            response.Claims.Iat.Should().Be(4102441200);
            response.Claims.Aal.Should().Be("aal1");
            response.Claims.SessionId.Should().Be("session-1");
            response.Claims.AdditionalClaims["count"].GetInt32().Should().Be(42);
            response.Claims.AdditionalClaims["ratio"].GetDouble().Should().Be(1.5);
            response.Claims.AdditionalClaims["verified"].GetBoolean().Should().BeTrue();
            response.Claims.AdditionalClaims["groups"].EnumerateArray().Should().HaveCount(2);
            response.Claims.AdditionalClaims["meta"].GetProperty("plan").GetString().Should().Be("pro");
            response.Claims.AdditionalClaims["meta"].GetProperty("tags")[1].ValueKind.Should().Be(JsonValueKind.Null);
            response.Claims.AdditionalClaims["nothing"].ValueKind.Should().Be(JsonValueKind.Null);
            response.Header.Should().Be(new JwtHeader { Alg = "RS256", Kid = "key-1", Typ = "JWT" });
            response.Signature.Should().Equal(Base64UrlEncoder.DecodeBytes(token.Split('.')[2]), "the signature is returned as its raw bytes");
        }
    }

    [TestMethod]
    [DataRow("a.b")]
    [DataRow("a.b.c")]
    [DataRow("a.b.c.d")]
    [DataRow("a.b.c.d.e.f")]
    [DataRow("W10.e30.c2ln")]
    [DataRow("e30.W10.c2ln")]
    [DataRow("e30.abcde.c2ln")]
    [DataRow("e30.e30.c2ln ")]
    public async Task GetClaimsAsync_ShouldThrowInvalidJwtWithoutRequests_GivenUnreadableToken(string token)
    {
        var getClaims = () => this.client.GetClaimsAsync(token);
        using (new AssertionScope())
        {
            (await getClaims.Should().ThrowAsync<GotrueException>().WithMessage("The token could not be read as a JWT.")).Which.Reason.Should().Be(InvalidJwt);
            this.server.CountReceivedRequests().Should().Be(0, "an unreadable token is refused before any request");
        }
    }

    [TestMethod]
    [DataRow("""{"exp":"soon"}""")]
    [DataRow("""{"exp":4102444800,"iss":1}""")]
    [DataRow("""{"exp":4102444800,"aud":{}}""")]
    [DataRow("""{"exp":4102444800,"nbf":null}""")]
    [DataRow("""{"sub":"user-123"}""")]
    public async Task GetClaimsAsync_ShouldThrowInvalidJwtWithoutRequests_GivenUnreadableOrMissingExpiry(string payload)
    {
        var getClaims = () => this.client.GetClaimsAsync(Unsigned(payload));
        using (new AssertionScope())
        {
            (await getClaims.Should().ThrowAsync<GotrueException>()).Which.Reason.Should().Be(InvalidJwt);
            this.server.CountReceivedRequests().Should().Be(0);
        }
    }

    [TestMethod]
    public async Task GetClaimsAsync_ShouldThrowInvalidJwtWithoutRequests_GivenEncryptedToken()
    {
        var getClaims = () => this.client.GetClaimsAsync(Encrypted());
        using (new AssertionScope())
        {
            (await getClaims.Should().ThrowAsync<GotrueException>()).Which.Reason.Should().Be(InvalidJwt, "an encrypted token has no readable exp");
            this.server.CountReceivedRequests().Should().Be(0);
        }
    }

    [TestMethod]
    public async Task GetClaimsAsync_ShouldThrowInvalidJwt_GivenEncryptedTokenAndAllowExpired()
    {
        var getClaims = () => this.client.GetClaimsAsync(Encrypted(), new GetClaimsOptions { AllowExpired = true });
        using (new AssertionScope())
        {
            (await getClaims.Should().ThrowAsync<GotrueException>().WithMessage("The token's claims could not be read.")).Which.Reason.Should()
                .Be(InvalidJwt, "an encrypted token has no claims to return; System.IdentityModel let an ArgumentNullException escape here");
            this.server.CountReceivedRequests("/user").Should().Be(1, "RSA-OAEP is not a signing algorithm, so the server verifies the token");
        }
    }

    [TestMethod]
    public async Task GetClaimsAsync_ShouldThrowInvalidJwtWithoutServerFallback_GivenEncryptedTokenWithSigningHeaderAndAllowExpired()
    {
        var token = $"{Segment(Rs256Header)}.a2V5.aXY.Y2lwaGVy.dGFn";
        var options = WithKeys(TestSigningKey.Rs256().Jwk) with { AllowExpired = true };
        var getClaims = () => this.client.GetClaimsAsync(token, options);
        using (new AssertionScope())
        {
            (await getClaims.Should().ThrowAsync<GotrueException>().WithMessage("The token could not be verified.")).Which.Reason.Should()
                .Be(InvalidJwt, "an encrypted token has no signature to verify");
            this.server.CountReceivedRequests().Should().Be(0);
        }
    }

    [TestMethod]
    [DataRow("0")]
    [DataRow("-5")]
    [DataRow("0.4")]
    [DataRow("\"1\"")]
    public async Task GetClaimsAsync_ShouldThrowInvalidJwt_GivenExpiryAtOrBeforeEpoch(string exp)
    {
        var key = TestSigningKey.Rs256();
        var getClaims = () => this.client.GetClaimsAsync(key.Token(Rs256Header, $$"""{"exp":{{exp}}}"""), WithKeys(key.Jwk));
        (await getClaims.Should().ThrowAsync<GotrueException>()).Which.Reason.Should().Be(InvalidJwt, "an exp at or before the epoch has passed");
    }

    [TestMethod]
    [DataRow("RS256")]
    [DataRow("RS256 key with another use")]
    [DataRow("RS256 key without alg")]
    [DataRow("RS256 key with padded modulus")]
    [DataRow("RS256 key in standard base64")]
    [DataRow("RS256 key of 1024 bits")]
    [DataRow("ES256")]
    [DataRow("ES256 key with padded coordinates")]
    [DataRow("ES256 key without alg")]
    [DataRow("ES384")]
    [DataRow("ES384 key without alg")]
    [DataRow("ES512")]
    [DataRow("ES512 key without alg")]
    public async Task GetClaimsAsync_ShouldVerifyLocally_GivenUsableKey(string scenario)
    {
        var (token, jwk) = scenario switch
        {
            "RS256" => Signed(TestSigningKey.Rs256()),
            "RS256 key with another use" => Signed(TestSigningKey.Rs256(), jwk => jwk with { Use = "enc" }),
            "RS256 key without alg" => Signed(TestSigningKey.Rs256(), jwk => jwk with { Alg = null }),
            "RS256 key with padded modulus" => Signed(TestSigningKey.Rs256(), jwk => jwk with { N = jwk.N + "==" }),
            "RS256 key in standard base64" => Signed(TestSigningKey.Rs256(), jwk => jwk with { N = ToStandardBase64(jwk.N!) }),
            "RS256 key of 1024 bits" => Signed(TestSigningKey.Rs256(keySize: 1024)),
            "ES256" => Signed(TestSigningKey.Ec(), header: Es256Header),
            "ES256 key with padded coordinates" => Signed(TestSigningKey.Ec(), jwk => jwk with { X = jwk.X + "=", Y = jwk.Y + "=" }, Es256Header),
            "ES256 key without alg" => Signed(TestSigningKey.Ec(), jwk => jwk with { Alg = null }, Es256Header),
            "ES384" => Signed(TestSigningKey.Ec("ES384"), header: Header("ES384")),
            "ES384 key without alg" => Signed(TestSigningKey.Ec("ES384"), jwk => jwk with { Alg = null }, Header("ES384")),
            "ES512" => Signed(TestSigningKey.Ec("ES512"), header: Header("ES512")),
            "ES512 key without alg" => Signed(TestSigningKey.Ec("ES512"), jwk => jwk with { Alg = null }, Header("ES512")),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null),
        };
        var response = await this.client.GetClaimsAsync(token, WithKeys(jwk));
        using (new AssertionScope())
        {
            response.Claims.Sub.Should().Be("user-123");
            this.server.CountReceivedRequests().Should().Be(0, "the token verified against the supplied key");
        }
    }

    [TestMethod]
    [DataRow("RS256 key without exponent")]
    [DataRow("RS256 key with an empty exponent")]
    [DataRow("RS256 key with an empty modulus")]
    [DataRow("RS256 key of 1016 bits")]
    [DataRow("RS256 key with whitespace in the modulus")]
    [DataRow("RS256 key with invalid base64 in the modulus")]
    [DataRow("RS256 token with an EC key")]
    [DataRow("RS256 token signed by another key")]
    [DataRow("RS256 token signed with PSS padding")]
    [DataRow("RS256 token with a tampered payload")]
    [DataRow("RS256 token without a signature")]
    [DataRow("RS256 token with a truncated signature")]
    [DataRow("RS256 token with a trailing newline")]
    [DataRow("ES256 key with a short coordinate")]
    [DataRow("ES256 key with an empty x")]
    [DataRow("ES256 key with an empty y")]
    [DataRow("ES256 token with a DER signature")]
    [DataRow("ES256 token with an RSA key")]
    [DataRow("ES256 token with an ES384 key")]
    [DataRow("ES384 token with an ES512 key")]
    [DataRow("ES384 token signed by another key")]
    [DataRow("ES384 token signed with SHA-256")]
    [DataRow("ES512 token with a tampered payload")]
    [DataRow("ES512 token with a DER signature")]
    public async Task GetClaimsAsync_ShouldThrowInvalidJwtWithoutServerFallback_GivenUnusableKeyOrSignature(string scenario)
    {
        var (token, jwk) = scenario switch
        {
            "RS256 key without exponent" => Signed(TestSigningKey.Rs256(), jwk => jwk with { E = null }),
            "RS256 key with an empty exponent" => Signed(TestSigningKey.Rs256(), jwk => jwk with { E = "" }),
            "RS256 key with an empty modulus" => Signed(TestSigningKey.Rs256(), jwk => jwk with { N = "" }),
            "RS256 key of 1016 bits" => Signed(TestSigningKey.Rs256BelowPlatformMinimum(keySize: 1016)),
            "RS256 key with whitespace in the modulus" => Signed(TestSigningKey.Rs256(), jwk => jwk with { N = jwk.N!.Insert(8, " ") }),
            "RS256 key with invalid base64 in the modulus" => Signed(TestSigningKey.Rs256(), jwk => jwk with { N = jwk.N!.Insert(8, "*") }),
            "RS256 token with an EC key" => (TestSigningKey.Rs256().Token(Rs256Header, Payload), TestSigningKey.Ec().Jwk),
            "RS256 token signed by another key" => (TestSigningKey.Rs256().Token(Rs256Header, Payload), TestSigningKey.Rs256().Jwk),
            "RS256 token signed with PSS padding" => SignedWithPss(),
            "RS256 token with a tampered payload" => Signed(TestSigningKey.Rs256(), tamper: token => Replace(token, 1, Segment($$"""{"sub":"admin","exp":{{FarFuture}}}"""))),
            "RS256 token without a signature" => Signed(TestSigningKey.Rs256(), tamper: token => Replace(token, 2, "")),
            "RS256 token with a truncated signature" => Signed(TestSigningKey.Rs256(), tamper: token => token.Substring(0, token.Length - 4)),
            "RS256 token with a trailing newline" => Signed(TestSigningKey.Rs256(), tamper: token => token + "\n"),
            "ES256 key with a short coordinate" => Signed(TestSigningKey.Ec(), jwk => jwk with { X = jwk.X!.Substring(0, 40) }, Es256Header),
            "ES256 key with an empty x" => Signed(TestSigningKey.Ec(), jwk => jwk with { X = "" }, Es256Header),
            "ES256 key with an empty y" => Signed(TestSigningKey.Ec(), jwk => jwk with { Y = "" }, Es256Header),
            "ES256 token with a DER signature" => Signed(TestSigningKey.Ec(format: DSASignatureFormat.Rfc3279DerSequence), header: Es256Header),
            "ES256 token with an RSA key" => (TestSigningKey.Ec().Token(Es256Header, Payload), TestSigningKey.Rs256().Jwk),
            "ES256 token with an ES384 key" => (TestSigningKey.Ec().Token(Es256Header, Payload), TestSigningKey.Ec("ES384").Jwk),
            "ES384 token with an ES512 key" => (TestSigningKey.Ec("ES384").Token(Header("ES384"), Payload), TestSigningKey.Ec("ES512").Jwk),
            "ES384 token signed by another key" => (TestSigningKey.Ec("ES384").Token(Header("ES384"), Payload), TestSigningKey.Ec("ES384").Jwk),
            "ES384 token signed with SHA-256" => SignedWithP384AndSha256(),
            "ES512 token with a tampered payload" => Signed(TestSigningKey.Ec("ES512"), header: Header("ES512"), tamper: token => Replace(token, 1, Segment($$"""{"sub":"admin","exp":{{FarFuture}}}"""))),
            "ES512 token with a DER signature" => Signed(TestSigningKey.Ec("ES512", format: DSASignatureFormat.Rfc3279DerSequence), header: Header("ES512")),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null),
        };
        var getClaims = () => this.client.GetClaimsAsync(token, WithKeys(jwk));
        using (new AssertionScope())
        {
            (await getClaims.Should().ThrowAsync<GotrueException>().WithMessage("The token could not be verified.")).Which.Reason.Should().Be(InvalidJwt);
            this.server.CountReceivedRequests().Should().Be(0, "a key that cannot verify the token must not trigger server fallback");
        }
    }

    [TestMethod]
    [DataRow("RS256 key with another alg")]
    [DataRow("RS256 key with lowercase kty")]
    [DataRow("RS256 key without kty")]
    [DataRow("ES256 key with lowercase crv")]
    [DataRow("ES256 key without crv")]
    [DataRow("ES256 key on P-384")]
    [DataRow("ES384 key on P-521")]
    [DataRow("ES512 key on P-384")]
    [DataRow("EdDSA key")]
    public async Task GetClaimsAsync_ShouldFallBackToServer_GivenKeyThatCannotBeBound(string scenario)
    {
        var (token, jwk) = scenario switch
        {
            "RS256 key with another alg" => Signed(TestSigningKey.Rs256(), jwk => jwk with { Alg = "RS512" }),
            "RS256 key with lowercase kty" => Signed(TestSigningKey.Rs256(), jwk => jwk with { Kty = "rsa" }),
            "RS256 key without kty" => Signed(TestSigningKey.Rs256(), jwk => jwk with { Kty = null }),
            "ES256 key with lowercase crv" => Signed(TestSigningKey.Ec(), jwk => jwk with { Crv = "p-256" }, Es256Header),
            "ES256 key without crv" => Signed(TestSigningKey.Ec(), jwk => jwk with { Crv = null }, Es256Header),
            "ES256 key on P-384" => Signed(TestSigningKey.Ec("ES384"), jwk => jwk with { Alg = "ES256" }, Es256Header),
            "ES384 key on P-521" => Signed(TestSigningKey.Ec("ES512"), jwk => jwk with { Alg = "ES384" }, Header("ES384")),
            "ES512 key on P-384" => Signed(TestSigningKey.Ec("ES384"), jwk => jwk with { Alg = "ES512" }, Header("ES512")),
            "EdDSA key" => Signed(TestSigningKey.Ec(), jwk => jwk with { Kty = "OKP", Crv = "Ed25519", Alg = "EdDSA" }, Es256Header),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null),
        };
        var response = await this.client.GetClaimsAsync(token, WithKeys(jwk));
        using (new AssertionScope())
        {
            response.Claims.Sub.Should().Be("user-123");
            this.server.CountReceivedRequests("/user").Should().Be(1, "the algorithm is bound from the key, never from the token header");
        }
    }

    [TestMethod]
    public async Task GetClaimsAsync_ShouldThrowInvalidJwt_GivenSignatureThatIsNotBase64UrlAndServerVerifiedToken()
    {
        var token = $"{SignedData("""{"alg":"RS256"}""", Payload)}.abcde";
        var getClaims = () => this.client.GetClaimsAsync(token);
        using (new AssertionScope())
        {
            (await getClaims.Should().ThrowAsync<GotrueException>().WithMessage("The token's signature could not be read.")).Which.Reason.Should()
                .Be(InvalidJwt, "the signature bytes cannot be returned");
            this.server.CountReceivedRequests("/user").Should().Be(1, "with no kid, the server verifies the token");
        }
    }

    private static GetClaimsOptions WithKeys(Jwk jwk) => new() { Jwks = new Jwks { Keys = new[] { jwk } } };

    private static (string Token, Jwk Jwk) Signed(TestSigningKey key, Func<Jwk, Jwk>? editKey = null, string header = Rs256Header, Func<string, string>? tamper = null)
    {
        var token = key.Token(header, Payload);
        return (tamper?.Invoke(token) ?? token, editKey?.Invoke(key.Jwk) ?? key.Jwk);
    }

    private static (string Token, Jwk Jwk) SignedWithPss()
    {
        using var rsa = RSA.Create(2048);
        var parameters = rsa.ExportParameters(false);
        var signedData = SignedData(Rs256Header, Payload);
        var signature = rsa.SignData(Encoding.ASCII.GetBytes(signedData), HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
        return ($"{signedData}.{Segment(signature)}", new Jwk { Kty = "RSA", Kid = "key-1", N = Segment(parameters.Modulus!), E = Segment(parameters.Exponent!) });
    }

    private static (string Token, Jwk Jwk) SignedWithP384AndSha256()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        var parameters = ecdsa.ExportParameters(false);
        var signedData = SignedData(Header("ES384"), Payload);
        var signature = ecdsa.SignData(Encoding.ASCII.GetBytes(signedData), HashAlgorithmName.SHA256);
        return ($"{signedData}.{Segment(signature)}", new Jwk { Kty = "EC", Kid = "key-1", Crv = "P-384", X = Segment(parameters.Q.X!), Y = Segment(parameters.Q.Y!) });
    }

    private static string Replace(string token, int segment, string value)
    {
        var parts = token.Split('.');
        parts[segment] = value;
        return string.Join(".", parts);
    }

    private static string ToStandardBase64(string base64Url) => Convert.ToBase64String(Base64UrlEncoder.DecodeBytes(base64Url));
}