namespace Supabase.Typegen.Project;

internal sealed record ProjectLookup(string? RootNamespace, string? PostgrestVersion, string? Problem)
{
    internal static ProjectLookup Found(string rootNamespace, string? postgrestVersion) => new(rootNamespace, postgrestVersion, null);

    internal static ProjectLookup Failed(string problem) => new(null, null, problem);
}
