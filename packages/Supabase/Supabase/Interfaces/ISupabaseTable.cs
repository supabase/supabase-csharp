using System.Threading.Tasks;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using Supabase.Realtime.Interfaces;
using static Supabase.Realtime.PostgresChanges.PostgresChangesOptions;

namespace Supabase.Interfaces;

/// <summary>
/// Contract representing a supabase wrapped postgrest <see cref="IPostgrestTable{TModel}"/>
/// </summary>
/// <typeparam name="TModel">Model that inherits from <see cref="BaseModel"/> that represents this Table</typeparam>
/// <typeparam name="TChannel">Class that implements <see cref="IRealtimeChannel"/></typeparam>
public interface ISupabaseTable<TModel, TChannel> : IPostgrestTable<TModel>
    where TModel : BaseModel, new()
    where TChannel : IRealtimeChannel
{
    /// <summary>
    /// Listens to this table's changes through Realtime. The first call joins a channel for the table, and
    /// connects Realtime first when it is not connected. A table opened by name listens to the table of that name; the
    /// models its changes carry are attached without the name, so write them back through the table, not through the
    /// model's own <c>Update</c> or <c>Delete</c>.
    /// </summary>
    /// <param name="listenType">The changes to listen to: inserts, updates, deletes, or all of them.</param>
    /// <param name="handler">Called with each change.</param>
    /// <returns>A task whose result is the table's channel, once subscribed.</returns>
    /// <example>
    /// <code><![CDATA[
    /// await client.From<Todo>().On(ListenType.Inserts, (sender, change) =>
    /// {
    ///     var todo = change.Model<Todo>();
    /// });
    /// ]]></code>
    /// </example>
    Task<TChannel> On(ListenType listenType, IRealtimeChannel.PostgresChangesHandler handler);
}