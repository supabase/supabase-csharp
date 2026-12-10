using System.Collections;
using System.Linq;

namespace Supabase.Postgrest.Common;

internal sealed record PatternList(IList Patterns)
{
    internal string Render() => $"{{{string.Join(",", this.Patterns.Cast<object?>().Select(Quoted))}}}";

    private static string Quoted(object? pattern) =>
        $"\"{WithWildcards(CriterionText.Of(pattern)).Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";

    private static string WithWildcards(string pattern) => pattern.Replace("%", "*");
}
