#region

using System;
using System.Globalization;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue.Claims;
using static Gotrue.Tests.Support.TestJwt;

#endregion

namespace Gotrue.Tests.Claims;

/// <summary>
///     The SDK's own JWT reader and base64url decoder: token shapes it recognises, edge values of exp, and the
///     padding and alphabet it tolerates in key material. Each case matches what System.IdentityModel.Tokens.Jwt
///     7.x did before it was replaced.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class DecodedJwtTests
{
    [TestMethod]
    [DataRow("a.b.c", true)]
    [DataRow("a.b.", true)]
    [DataRow("a.b.c\n", true)]
    [DataRow("a..c.d.e", true)]
    [DataRow("a.b.c\r\n", false)]
    [DataRow("a.b.c\n\n", false)]
    [DataRow("\na.b.c", false)]
    [DataRow("a.b..d.e", false)]
    [DataRow("a.b.c.d.e\n", true)]
    [DataRow(" ", false)]
    [DataRow(null, false)]
    public void CanRead_ShouldMatchCompactSerialization(string? token, bool expected) =>
        DecodedJwt.CanRead(token).Should().Be(expected, "a JWS has three base64url segments and a JWE five (RFC 7515 §7.1, RFC 7516 §7.1)");

    [TestMethod]
    [DataRow(256000, true)]
    [DataRow(256001, false)]
    public void CanRead_ShouldBoundTokenLength(int length, bool expected) =>
        DecodedJwt.CanRead(new string('a', length - 4) + ".b.c").Should().Be(expected);

    [TestMethod]
    [DataRow("253402300799", "9999-12-31T23:59:59.0000000Z")]
    [DataRow("253402300800", "9999-12-31T23:59:59.9999999Z")]
    [DataRow("9223372036854775807", "9999-12-31T23:59:59.9999999Z")]
    [DataRow("-9223372036854775808", "1970-01-01T00:00:00.0000000Z")]
    [DataRow("1,\"exp\":1700000000", "2023-11-14T22:13:20.0000000Z")]
    [DataRow("\"4102444800\"", "2100-01-01T00:00:00.0000000Z")]
    [DataRow("\" +4102444800 \"", "2100-01-01T00:00:00.0000000Z")]
    [DataRow("4.1024448e9", "2100-01-01T00:00:00.0000000Z")]
    [DataRow("4102444800.5", "2100-01-01T00:00:00.0000000Z")]
    [DataRow("4102444801.5", "2100-01-01T00:00:02.0000000Z")]
    public void ExpiresAt_ShouldReadNumericDate(string exp, string expected) =>
        DecodedJwt.Read(Unsigned($$"""{"exp":{{exp}}}""")).ExpiresAt!.Value.ToString("o").Should().Be(expected,
            "times clamp to the DateTime range, a repeated claim reads its last value and fractions round half to even");

    [TestMethod]
    public void ExpiresAt_ShouldBeUtc() =>
        DecodedJwt.Read(Unsigned("""{"exp":1}""")).ExpiresAt!.Value.Kind.Should().Be(DateTimeKind.Utc);

    [TestMethod]
    [DataRow("""{"alg":"RS256","kid":"key-1"}""", "RS256", "key-1")]
    [DataRow("""{"alg":256,"kid":true}""", "", "")]
    [DataRow("""{"alg":null,"kid":{"id": 1}}""", null, """{"id": 1}""")]
    [DataRow("""{"alg":"HS256","alg":"RS256"}""", "RS256", null)]
    public void Header_ShouldReadAlgAndKidAsText(string header, string? alg, string? kid)
    {
        var token = DecodedJwt.Read(Unsigned("{}", header));
        (token.Alg, token.Kid).Should().Be((alg, kid), "non-text parameters read as IdentityModel read them");
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    public void Read_ShouldThrowArgumentNullException_GivenNoToken(string? token)
    {
        var read = () => DecodedJwt.Read(token!);
        read.Should().ThrowExactly<ArgumentNullException>().WithParameterName("token");
    }

    [TestMethod]
    [DataRow("""{"c":"aal1"}""", "aal1")]
    [DataRow("""{"c":true}""", "True")]
    [DataRow("""{"c":false}""", "False")]
    [DataRow("""{"c":42}""", "42")]
    [DataRow("""{"c":{"a":1}}""", """{"a":1}""")]
    [DataRow("""{"c":null}""", null)]
    [DataRow("""{"d":"aal1"}""", null)]
    public void ClaimText_ShouldReadTheClaimAsText(string payload, string? expected) =>
        DecodedJwt.Read(Unsigned(payload)).ClaimText("c").Should().Be(expected);

    [TestMethod]
    public void ClaimText_ShouldFormatAFractionalNumberWithTheCurrentCulture() =>
        DecodedJwt.Read(Unsigned("""{"c":1.5}""")).ClaimText("c").Should()
            .Be(1.5.ToString(CultureInfo.CurrentCulture), "IdentityModel formatted claim values with the current culture");

    [TestMethod]
    public void Read_ShouldThrowArgumentException_GivenPayloadThatIsNotUtf8()
    {
        var token = $"{Segment(Rs256Header)}.{Segment(new byte[] { 0x7b, 0x22, 0x61, 0x22, 0x3a, 0x22, 0xff, 0x22, 0x7d })}.c2ln";
        var read = () => DecodedJwt.Read(token);
        read.Should().Throw<ArgumentException>("JSON text is UTF-8, RFC 8259 §8.1");
    }

    [TestMethod]
    [DataRow("""{"cty":["JWT",1]}""")]
    [DataRow("""{"cty":[null]}""")]
    public void Read_ShouldThrowArgumentException_GivenContentTypeArrayOfNonText(string header)
    {
        var read = () => DecodedJwt.Read(Unsigned("{}", header));
        read.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public void Read_ShouldReadHeaderOnly_GivenEncryptedToken()
    {
        var token = DecodedJwt.Read(Encrypted());
        (token.Alg, token.RawPayload, token.ExpiresAt).Should().Be(("RSA-OAEP", (string?) null, (DateTime?) null));
    }

    [TestMethod]
    [DataRow("AQAB", new byte[] { 1, 0, 1 })]
    [DataRow("-_8", new byte[] { 0xfb, 0xff })]
    [DataRow("+/8", new byte[] { 0xfb, 0xff })]
    [DataRow("-_8=", new byte[] { 0xfb, 0xff })]
    [DataRow("AQ==", new byte[] { 1 })]
    [DataRow("", new byte[0])]
    public void Base64UrlDecode_ShouldDecode(string text, byte[] expected) =>
        Base64Url.Decode(text).Should().Equal(expected, "base64url (RFC 4648 §5), tolerating correct padding and the standard alphabet");

    [TestMethod]
    [DataRow("AQ=")]
    [DataRow("-_8==")]
    [DataRow("A")]
    [DataRow("AQ AB")]
    [DataRow("AQ\nAB")]
    [DataRow("AQ*B")]
    [DataRow("A=QB")]
    public void Base64UrlDecode_ShouldThrowFormatException_GivenMalformedText(string text)
    {
        var decode = () => Base64Url.Decode(text);
        decode.Should().Throw<FormatException>();
    }
}