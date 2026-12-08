using System.Globalization;
using System.Text;

namespace Supabase.Typegen.CSharp;

internal static class Literal
{
    internal static string Of(string value)
    {
        var literal = new StringBuilder("\"");
        foreach (var character in value)
            literal.Append(Escaped(character));

        return literal.Append('"').ToString();
    }

    private static string Escaped(char character) =>
        character switch
        {
            '"' => "\\\"",
            '\\' => "\\\\",
            _ when char.IsControl(character) => $"\\u{((int) character).ToString("x4", CultureInfo.InvariantCulture)}",
            _ => character.ToString()
        };
}
