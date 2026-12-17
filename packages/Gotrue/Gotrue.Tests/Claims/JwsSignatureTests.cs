#region

using FluentAssertions;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue.Claims;

#endregion

namespace Gotrue.Tests.Claims;

/// <summary>
///     The signature check on its own. GetClaimsAsync only reaches it with an algorithm bound from the key, so the
///     cases its callers filter out are pinned here.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class JwsSignatureTests
{
    [TestMethod]
    [DataRow("RS512")]
    [DataRow("PS256")]
    [DataRow("HS256")]
    [DataRow("none")]
    public void IsValid_ShouldBeFalse_GivenUnsupportedAlgorithm(string alg)
    {
        var key = TestSigningKey.Rs256();
        var token = DecodedJwt.Read(key.Token($$"""{"alg":"{{alg}}","kid":"key-1"}""", """{"exp":4102444800}"""));
        JwsSignature.IsValid(token, key.Jwk, alg).Should().BeFalse("only RS256, ES256, ES384 and ES512 are verified, even when the RSA signature itself is sound");
    }

    [TestMethod]
    [DataRow("ES256", "ES384")]
    [DataRow("ES384", "ES512")]
    [DataRow("ES512", "ES256")]
    public void IsValid_ShouldBeFalse_GivenAlgorithmOtherThanTheKeys(string keyAlg, string alg)
    {
        var key = TestSigningKey.Ec(keyAlg);
        var token = DecodedJwt.Read(key.Token($$"""{"alg":"{{alg}}","kid":"key-1"}""", """{"exp":4102444800}"""));
        JwsSignature.IsValid(token, key.Jwk, alg).Should().BeFalse("the algorithm fixes the curve and the hash");
    }
}
