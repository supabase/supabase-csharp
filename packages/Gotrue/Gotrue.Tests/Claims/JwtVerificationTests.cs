#region

using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue.Claims;

#endregion

namespace Gotrue.Tests.Claims;

/// <summary>
///     Which signing algorithms are verified locally, RS256 always and ES256, ES384 and ES512 only where the platform's
///     ECDsa has the curve, and how a key binds its algorithm.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class JwtVerificationTests
{
    [TestMethod]
    [DataRow("RS256", false, true)]
    [DataRow("ES256", true, true)]
    [DataRow("ES256", false, false)]
    [DataRow("ES384", true, true)]
    [DataRow("ES384", false, false)]
    [DataRow("ES512", true, true)]
    [DataRow("ES512", false, false)]
    [DataRow("RS512", true, false)]
    [DataRow("HS256", true, false)]
    [DataRow(null, true, false)]
    public void CanVerify_ShouldMatchPlatformSupport(string? alg, bool curveAvailable, bool expected) =>
        JwtVerification.CanVerify(alg, _ => curveAvailable).Should().Be(expected, "platforms without ECDsa, such as Unity, verify EC tokens on the server (issue #481)");

    [TestMethod]
    [DataRow("ES256", true)]
    [DataRow("ES384", false)]
    [DataRow("ES512", false)]
    public void CanVerify_ShouldNeedTheAlgorithmsCurve_GivenPlatformWithOnlyP256(string alg, bool expected) =>
        JwtVerification.CanVerify(alg, crv => crv == "P-256").Should().Be(expected, "a curve the platform's ECDsa lacks is verified on the server");

    [TestMethod]
    [DataRow("RSA", "RS256", null, true, "RS256")]
    [DataRow("RSA", null, null, false, "RS256")]
    [DataRow("RSA", "RS512", null, true, null)]
    [DataRow("EC", "ES256", "P-256", true, "ES256")]
    [DataRow("EC", "ES384", "P-384", true, "ES384")]
    [DataRow("EC", "ES512", "P-521", true, "ES512")]
    [DataRow("EC", null, "P-256", true, "ES256")]
    [DataRow("EC", null, "P-384", true, "ES384")]
    [DataRow("EC", null, "P-521", true, "ES512")]
    [DataRow("EC", "ES256", "P-384", true, null)]
    [DataRow("EC", "ES384", "P-521", true, null)]
    [DataRow("EC", "ES512", "P-256", true, null)]
    [DataRow("EC", "ES256", null, true, null)]
    [DataRow("EC", "RS256", "P-256", true, null)]
    [DataRow("EC", "ES384", "P-384", false, null)]
    [DataRow("RSA", "ES256", null, true, null)]
    [DataRow("OKP", "EdDSA", "Ed25519", true, null)]
    [DataRow(null, null, null, true, null)]
    public void Bind_ShouldBindAlgorithmFromKey(string? kty, string? alg, string? crv, bool curveAvailable, string? expected) =>
        JwtVerification.Bind(new Jwk { Kty = kty, Alg = alg, Crv = crv }, bound => JwtVerification.CanVerify(bound, _ => curveAvailable)).Should()
            .Be(expected, "the key's alg must agree with its kty and crv, and a key that cannot be bound is verified on the server");
}
