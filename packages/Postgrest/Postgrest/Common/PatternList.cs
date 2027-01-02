using System.Collections;
using System.Linq;

namespace Supabase.Postgrest.Common;

internal sealed record PatternList(IList Patterns)
{
    internal string Render() => $"{{{string.Join(",", this.Patterns.Cast<object?>().Select(Quoted))}}}";

    private static string Quoted(object? pattern) =>
        FilterParameter.Quoted(WithWildcards(CriterionText.Of(pattern)));

    private static string WithWildcards(string pattern) => pattern.Replace("%", "*");
}
