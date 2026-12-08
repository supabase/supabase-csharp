using System;
using System.Linq;
using System.Text;

namespace Supabase.Gotrue.Claims;

/// <summary>
/// Base64url encoding and decoding (RFC 4648 §5) for JWT segments and JWK members.
/// </summary>
internal static class Base64Url
{
    /// <summary>
    /// Decodes base64url text. Correct trailing '=' padding and the standard alphabet's '+' and '/' are
    /// tolerated, as some key publishers emit them; anything else, whitespace included, is rejected.
    /// </summary>
    /// <exception cref="FormatException">The text is not base64url.</exception>
    internal static byte[] Decode(string text)
    {
        var unpadded = text.TrimEnd('=');
        if (unpadded.Length % 4 == 1 || !HasCorrectPadding(text, unpadded) || !unpadded.All(IsBase64UrlCharacter))
        {
            throw new FormatException("The text is not base64url.");
        }
        var standard = new StringBuilder(unpadded, unpadded.Length + 3)
            .Replace('-', '+')
            .Replace('_', '/')
            .Append('=', (4 - (unpadded.Length % 4)) % 4);
        return Convert.FromBase64String(standard.ToString());
    }

    /// <summary>
    /// Encodes bytes as unpadded base64url text.
    /// </summary>
    internal static string Encode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>Whether the text is either unpadded, or padded out to a whole number of four-character groups.</summary>
    private static bool HasCorrectPadding(string text, string unpadded) =>
        text.Length == unpadded.Length || (text.Length % 4 == 0 && text.Length - unpadded.Length <= 2);

    /// <summary>
    /// Whether the character belongs to the base64url alphabet, or to the standard alphabet's '+' and '/'.
    /// </summary>
    internal static bool IsBase64UrlCharacter(char character) => IsUrlSafeCharacter(character) || character is '+' or '/';

    /// <summary>
    /// Whether the character belongs to the base64url alphabet: A-Z, a-z, 0-9, '-' and '_'.
    /// </summary>
    internal static bool IsUrlSafeCharacter(char character) =>
        character is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_';
}