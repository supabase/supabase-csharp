using System.Text;

namespace Supabase.Typegen.CSharp;

internal static class Identifier
{
    private const string Fallback = "Value";

    internal static string Pascal(string name) =>
        Valid(string.Concat(Words(name).Select(Capitalized)));

    internal static string Camel(string pascal) =>
        $"{char.ToLowerInvariant(pascal[0])}{pascal[1..]}";

    private static IEnumerable<string> Words(string name) =>
        Split(name).Where(word => word.Length > 0);

    private static IEnumerable<string> Split(string name)
    {
        var word = new StringBuilder();
        foreach (var character in name)
        {
            if (char.IsLetterOrDigit(character))
            {
                word.Append(character);
                continue;
            }

            yield return word.ToString();
            word.Clear();
        }

        yield return word.ToString();
    }

    private static string Capitalized(string word) =>
        word.All(character => !char.IsLower(character))
            ? $"{word[0]}{word[1..].ToLowerInvariant()}"
            : $"{char.ToUpperInvariant(word[0])}{word[1..]}";

    private static string Valid(string identifier) =>
        identifier.Length == 0 ? Fallback : char.IsDigit(identifier[0]) ? $"_{identifier}" : identifier;
}
