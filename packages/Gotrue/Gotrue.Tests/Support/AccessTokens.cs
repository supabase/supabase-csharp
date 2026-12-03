#region

using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.IdentityModel.Tokens;

#endregion

namespace Gotrue.Tests.Support;

/// <summary>
///     Signed access tokens with fixed claims, so tests that decode a token never depend on the clock.
/// </summary>
internal static class AccessTokens
{
    private const long IssuedAt = 1700000000;
    private const long ExpiresAt = 4102444800;
    private const string SigningKey = "test-signing-key-with-at-least-32-characters";

    internal static string Valid() => Create(new JwtPayload { { "exp", ExpiresAt }, { "iat", IssuedAt } });

    internal static string WithAssuranceLevel(string level, string method) =>
        Create(new JwtPayload
        {
            { "exp", ExpiresAt },
            { "iat", IssuedAt },
            { "aal", level },
            { "amr", new[] { new Dictionary<string, object> { { "method", method }, { "timestamp", IssuedAt } } } },
        });

    private static string Create(JwtPayload payload) =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            new JwtHeader(new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)), SecurityAlgorithms.HmacSha256)), payload));
}
