using Supabase.Typegen.Schema;

namespace Supabase.Typegen.CSharp;

internal sealed record RelationProperty(string Name, Relation Target, string ForeignKey, bool IsToMany)
{
    internal static ILookup<Relation, RelationProperty> Of(IReadOnlyList<RelationLink> links)
    {
        var pairs = links.GroupBy(link => (link.Referencing, link.Referenced)).ToDictionary(pair => pair.Key, pair => pair.Count());

        string NameOf(RelationLink link, Relation other) =>
            pairs[(link.Referencing, link.Referenced)] > 1
                ? $"{Identifier.Pascal(other.Name)}By{Identifier.Pascal(string.Join("_", link.Columns))}"
                : Identifier.Pascal(other.Name);

        return links
            .SelectMany(link => new[]
            {
                (Owner: link.Referencing, Property: new RelationProperty(NameOf(link, link.Referenced), link.Referenced, link.ForeignKey, false)),
                (Owner: link.Referenced, Property: new RelationProperty(NameOf(link, link.Referencing), link.Referencing, link.ForeignKey, !link.IsOneToOne))
            })
            .ToLookup(entry => entry.Owner, entry => entry.Property);
    }
}
