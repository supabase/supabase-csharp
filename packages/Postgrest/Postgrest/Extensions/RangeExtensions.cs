namespace Supabase.Postgrest.Extensions;


/// <summary>
/// Writes an <see cref="IntRange"/> as a Postgres range literal.
/// See <see href="https://www.postgresql.org/docs/current/rangetypes.html"/>.
/// </summary>
public static class RangeExtensions
{
    /// <summary>
    /// Transforms a C# Range to a Postgrest String.
    /// </summary>
    /// <param name="range"></param>
    /// <returns></returns>
    internal static string ToPostgresString(this IntRange range) => $"[{range.Start},{range.End}]";
}
