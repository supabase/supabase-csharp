#region

using FluentAssertions;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue.Claims;

#endregion

namespace Gotrue.Tests.Claims;

/// <summary>
///     The signature check on its own. GetClaimsAsync only reaches it for RS256 and ES256 tokens, so the cases its
///     callers filter out are pinned here.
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
    public void IsValid_ShouldBeFalse_GivenAlgorithmOtherThanRs256OrEs256(string alg)
    {
        var key = TestSigningKey.Rs256();
        var token = DecodedJwt.Read(key.Token($$"""{"alg":"{{alg}}","kid":"key-1"}""", """{"exp":4102444800}"""));
        JwsSignature.IsValid(token, key.Jwk).Should().BeFalse("only RS256 and ES256 are verified, even when the RSA signature itself is sound");
    }
}
