using Supabase.Core.Attributes;

namespace Supabase.Postgrest.WriteServerTime;

/// <summary>
/// The database server's current time, for a <c>date</c>, <c>time</c>, <c>timestamp</c> or <c>timestamptz</c> column
/// of a row to insert or update. It is sent as <c>"now"</c>, which PostgreSQL reads as the time its transaction
/// started, so every column and every row of one request gets the same time. The client's clock is never used.
/// </summary>
/// <example>
/// <code><![CDATA[
/// await client.Table<Books>().InsertAsync(new BooksInsert(authorId: 2, title: "Dune") { PublishedAt = ServerTime.Now });
/// await client.Table<Books>().Where(book => book.Id == 7).UpdateAsync(new BooksUpdate { UpdatedAt = ServerTime.Now });
/// ]]></code>
/// </example>
public sealed class ServerTime
{
    private ServerTime()
    {
    }

    /// <summary>
    /// The database server's current time. Assign it to a column typed <see cref="ServerTimeOr{T}"/>.
    /// </summary>
    [PartialCapability("database.generated_types.server_time", "Generate with `supabase gen types --lang json | dotnet tool run supabase-typegen` until the CLI registers `--lang csharp`.")]
    public static ServerTime Now { get; } = new();
}
