namespace Supabase.Typegen.CSharp;

internal sealed class NameScope
{
    private readonly HashSet<string> taken;

    internal NameScope(IEnumerable<string> reserved) => this.taken = new HashSet<string>(reserved, StringComparer.Ordinal);

    internal string Claim(string wanted)
    {
        var name = wanted;
        for (var suffix = 2; !this.taken.Add(name); suffix++)
            name = $"{wanted}{suffix}";

        return name;
    }
}
