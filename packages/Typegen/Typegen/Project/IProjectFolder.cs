namespace Supabase.Typegen.Project;

internal interface IProjectFolder
{
    Task<ProjectLookup> ReadAsync(CancellationToken cancellationToken);
}
