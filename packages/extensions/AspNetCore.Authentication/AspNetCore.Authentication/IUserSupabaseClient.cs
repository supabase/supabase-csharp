using System.Threading.Tasks;
using Supabase.Functions.Interfaces;
using Supabase.Interfaces;
using Supabase.Postgrest.Interfaces;
using Supabase.Postgrest.Models;
using Supabase.Postgrest.Responses;
using Supabase.Realtime;
using Supabase.Storage;
using Supabase.Storage.Interfaces;

namespace Supabase.AspNetCore.Authentication;

/// <summary>
/// Calls the project's Database, Storage and Edge Functions as the user of the current HTTP request, so Row Level
/// Security applies. Each request carries the access token the request was authenticated with, or only the project's
/// publishable key when the request has no authenticated user. Registered by
/// <see cref="SupabaseUserClientServiceCollectionExtensions.AddSupabaseUserClient"/>.
/// </summary>
/// <example>
/// <code><![CDATA[
/// app.MapGet("/todos", async (IUserSupabaseClient supabase) =>
///     (await supabase.From<Todo>().Get()).Models)
///     .RequireAuthorization();
/// ]]></code>
/// </example>
public interface IUserSupabaseClient
{
    /// <summary>The Database client.</summary>
    IPostgrestClient Postgrest { get; }

    /// <summary>The Storage client.</summary>
    IStorageClient<Bucket, FileObject> Storage { get; }

    /// <summary>The Edge Functions client.</summary>
    IFunctionsClient Functions { get; }

    /// <summary>Queries the table <typeparamref name="TModel"/> is mapped to.</summary>
    /// <typeparam name="TModel">The model whose <c>[Table]</c> attribute names the table.</typeparam>
    /// <returns>A query on the table.</returns>
    ISupabaseTable<TModel, RealtimeChannel> From<TModel>() where TModel : BaseModel, new();

    /// <summary>Queries <paramref name="tableName"/>, read into <typeparamref name="TModel"/>.</summary>
    /// <typeparam name="TModel">The model each row is read into.</typeparam>
    /// <param name="tableName">The table to query.</param>
    /// <returns>A query on the table.</returns>
    ISupabaseTable<TModel, RealtimeChannel> From<TModel>(string tableName) where TModel : BaseModel, new();

    /// <summary>Calls a Postgres function.</summary>
    /// <param name="procedureName">The function's name.</param>
    /// <param name="parameters">The function's arguments, or null.</param>
    /// <returns>The function's response.</returns>
    Task<BaseResponse> Rpc(string procedureName, object? parameters);

    /// <summary>Calls a Postgres function and reads its result into <typeparamref name="TModeledResponse"/>.</summary>
    /// <typeparam name="TModeledResponse">The type the result is read into.</typeparam>
    /// <param name="procedureName">The function's name.</param>
    /// <param name="parameters">The function's arguments, or null.</param>
    /// <returns>The function's result.</returns>
    Task<TModeledResponse?> Rpc<TModeledResponse>(string procedureName, object? parameters);
}
